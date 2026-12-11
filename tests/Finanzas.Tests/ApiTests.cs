using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Finanzas.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Finanzas.Tests;

/// <summary>
/// Levanta la API contra una base de datos MySQL/MariaDB temporal (se borra al terminar).
/// Necesita un servidor en localhost:3306; se configura con la variable FINANZAS_TEST_MYSQL.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string _db = "finanzas_test_" + Guid.NewGuid().ToString("N")[..8];

    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        var server = Environment.GetEnvironmentVariable("FINANZAS_TEST_MYSQL") ?? "Server=localhost;Port=3306;User=root;Password=;";
        builder.UseSetting("ConnectionStrings:Finanzas", $"{server.TrimEnd(';')};Database={_db};");
        builder.UseSetting("SeedDemoData", "false");
    }

    public Task InitializeAsync() => Task.CompletedTask;

    async Task IAsyncLifetime.DisposeAsync()
    {
        using (var scope = Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<FinanzasDbContext>().Database.EnsureDeletedAsync();
        await base.DisposeAsync();
    }
}

public class ApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private readonly HttpClient _client = factory.CreateClient();

    private async Task<int> CreateAccount(string name, decimal initial = 0)
    {
        var res = await _client.PostAsJsonAsync("/api/accounts", new { name, type = "Corriente", initialBalance = initial }, Json);
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        return (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    private async Task<int> CreateCategory(string name, string kind)
    {
        var res = await _client.PostAsJsonAsync("/api/categories", new { name, kind }, Json);
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        return (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    private async Task<decimal> BalanceOf(int accountId)
    {
        var accounts = await _client.GetFromJsonAsync<JsonElement>("/api/accounts");
        return accounts.EnumerateArray().Single(a => a.GetProperty("id").GetInt32() == accountId).GetProperty("balance").GetDecimal();
    }

    [Fact]
    public async Task Serves_the_web_interface()
    {
        var html = await _client.GetStringAsync("/");
        Assert.Contains("Finanzas", html);
        Assert.Contains("tailwindcss", html);
    }

    [Fact]
    public async Task Transactions_update_account_balances()
    {
        var a = await CreateAccount("Principal " + Guid.NewGuid(), 100);
        var b = await CreateAccount("Hucha " + Guid.NewGuid());
        var food = await CreateCategory("Comida " + Guid.NewGuid(), "Gasto");

        var r1 = await _client.PostAsJsonAsync("/api/transactions", new { accountId = a, type = "Gasto", amount = 30.5m, date = "2026-12-01", categoryId = food, description = "Súper" }, Json);
        var r2 = await _client.PostAsJsonAsync("/api/transactions", new { accountId = a, type = "Transferencia", amount = 50m, date = "2026-12-02", targetAccountId = b }, Json);
        Assert.Equal(HttpStatusCode.Created, r1.StatusCode);
        Assert.Equal(HttpStatusCode.Created, r2.StatusCode);

        Assert.Equal(19.5m, await BalanceOf(a));
        Assert.Equal(50m, await BalanceOf(b));
    }

    [Fact]
    public async Task Invalid_transaction_returns_validation_problem()
    {
        var a = await CreateAccount("Val " + Guid.NewGuid());
        var res = await _client.PostAsJsonAsync("/api/transactions", new { accountId = a, type = "Transferencia", amount = 10m, date = "2026-12-01", targetAccountId = a }, Json);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Contains("misma", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Budget_upsert_and_usage()
    {
        var a = await CreateAccount("Bud " + Guid.NewGuid());
        var cat = await CreateCategory("Ocio " + Guid.NewGuid(), "Gasto");
        await _client.PostAsJsonAsync("/api/budgets", new { categoryId = cat, year = 2026, month = 12, limit = 100m }, Json);
        await _client.PostAsJsonAsync("/api/budgets", new { categoryId = cat, year = 2026, month = 12, limit = 80m }, Json); // actualiza
        await _client.PostAsJsonAsync("/api/transactions", new { accountId = a, type = "Gasto", amount = 70m, date = "2026-12-05", categoryId = cat }, Json);

        var budgets = await _client.GetFromJsonAsync<JsonElement>("/api/budgets?year=2026&month=12");
        var mine = budgets.EnumerateArray().Single(b => b.GetProperty("categoryId").GetInt32() == cat);
        Assert.Equal(80m, mine.GetProperty("limit").GetDecimal());
        Assert.Equal(70m, mine.GetProperty("spent").GetDecimal());
        Assert.Equal("Aviso", mine.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Goal_contributions_never_go_negative()
    {
        var res = await _client.PostAsJsonAsync("/api/goals", new { name = "Moto", targetAmount = 1000m, currentAmount = 100m }, Json);
        var id = (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        var up = await (await _client.PostAsJsonAsync($"/api/goals/{id}/contribute", new { amount = 150m }, Json)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(250m, up.GetProperty("currentAmount").GetDecimal());

        var down = await (await _client.PostAsJsonAsync($"/api/goals/{id}/contribute", new { amount = -999m }, Json)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0m, down.GetProperty("currentAmount").GetDecimal());
    }

    [Fact]
    public async Task Dashboard_and_csv_export_work()
    {
        var dash = await _client.GetFromJsonAsync<JsonElement>("/api/dashboard?year=2026&month=12");
        Assert.Equal(6, dash.GetProperty("trend").GetArrayLength());
        Assert.Equal(6, dash.GetProperty("netWorthHistory").GetArrayLength());

        var csv = await _client.GetAsync("/api/transactions/export.csv");
        Assert.Equal("text/csv", csv.Content.Headers.ContentType?.MediaType);
        Assert.StartsWith("Fecha;Tipo;Importe", (await csv.Content.ReadAsStringAsync()).TrimStart('﻿'));
    }

    [Fact]
    public async Task Deleting_category_keeps_transactions_uncategorized()
    {
        var a = await CreateAccount("Del " + Guid.NewGuid());
        var cat = await CreateCategory("Temporal " + Guid.NewGuid(), "Gasto");
        await _client.PostAsJsonAsync("/api/transactions", new { accountId = a, type = "Gasto", amount = 5m, date = "2026-12-03", categoryId = cat, description = "x" }, Json);

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/categories/{cat}")).StatusCode);
        var txs = await _client.GetFromJsonAsync<JsonElement>($"/api/transactions?accountId={a}");
        var t = Assert.Single(txs.EnumerateArray());
        Assert.Equal(JsonValueKind.Null, t.GetProperty("categoryId").ValueKind);
    }
}
