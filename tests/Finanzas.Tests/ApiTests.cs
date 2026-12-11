using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Finanzas.Api.Endpoints;
using Finanzas.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Finanzas.Tests;

/// <summary>
/// Levanta la API contra una base de datos MySQL/MariaDB temporal creada con las migraciones (se borra al terminar).
/// Necesita un servidor accesible; se configura con la variable FINANZAS_TEST_MYSQL.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string _db = "finanzas_test_" + Guid.NewGuid().ToString("N")[..8];

    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        var server = Environment.GetEnvironmentVariable("FINANZAS_TEST_MYSQL") ?? "Server=localhost;Port=3306;User=root;Password=;";
        builder.UseSetting("ConnectionStrings:Finanzas", $"{server.TrimEnd(';')};Database={_db};");
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("RateLimiting:AuthPerMinute", "1000");
    }

    public Task InitializeAsync() => Task.CompletedTask;

    async Task IAsyncLifetime.DisposeAsync()
    {
        using (var scope = Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<FinanzasDbContext>().Database.EnsureDeletedAsync();
        await base.DisposeAsync();
    }

    /// <summary>Cliente con una sesión iniciada para un usuario nuevo.</summary>
    public async Task<HttpClient> CreateUserClientAsync(bool demoData = false)
    {
        var client = CreateClient(); // guarda cookies entre peticiones
        var email = $"test-{Guid.NewGuid():N}@finanzas.test";
        var password = "Test-" + Guid.NewGuid().ToString("N")[..12] + "!9aA";
        (await client.PostAsJsonAsync("/api/auth/register", new { email, password })).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync("/api/auth/login?useCookies=true", new { email, password })).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync("/api/onboarding", new { demoData })).EnsureSuccessStatusCode();
        return client;
    }
}

public class ApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private static async Task<int> CreateAccount(HttpClient c, string name, decimal initial = 0)
    {
        var res = await c.PostAsJsonAsync("/api/accounts", new { name, type = "Corriente", initialBalance = initial }, Json);
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        return (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    private static async Task<int> CreateCategory(HttpClient c, string name, string kind)
    {
        var res = await c.PostAsJsonAsync("/api/categories", new { name, kind }, Json);
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        return (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    private static async Task<decimal> BalanceOf(HttpClient c, int accountId)
    {
        var accounts = await c.GetFromJsonAsync<JsonElement>("/api/accounts");
        return accounts.EnumerateArray().Single(a => a.GetProperty("id").GetInt32() == accountId).GetProperty("balance").GetDecimal();
    }

    [Fact]
    public async Task Serves_the_web_interface_with_compiled_css_and_security_headers()
    {
        var res = await factory.CreateClient().GetAsync("/");
        var html = await res.Content.ReadAsStringAsync();
        Assert.Contains("css/app.css", html);
        Assert.DoesNotContain("cdn.", html);
        Assert.Contains("default-src 'self'", res.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal("DENY", res.Headers.GetValues("X-Frame-Options").Single());
    }

    [Fact]
    public async Task Health_endpoints_report_healthy()
    {
        var c = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/health/live")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/health/ready")).StatusCode);
    }

    [Theory]
    [InlineData("/api/accounts")]
    [InlineData("/api/transactions")]
    [InlineData("/api/dashboard")]
    [InlineData("/api/me")]
    public async Task Api_requires_authentication(string url)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Wrong_password_is_rejected()
    {
        var c = factory.CreateClient();
        var email = $"x-{Guid.NewGuid():N}@finanzas.test";
        await c.PostAsJsonAsync("/api/auth/register", new { email, password = "Correcta-123!" });
        var res = await c.PostAsJsonAsync("/api/auth/login?useCookies=true", new { email, password = "Incorrecta-123!" });
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Onboarding_creates_default_categories_and_optional_demo_data()
    {
        var empty = await factory.CreateUserClientAsync(demoData: false);
        Assert.Equal(9, (await empty.GetFromJsonAsync<JsonElement>("/api/categories")).GetArrayLength());
        Assert.Equal(0, (await empty.GetFromJsonAsync<JsonElement>("/api/accounts")).GetArrayLength());

        var demo = await factory.CreateUserClientAsync(demoData: true);
        Assert.Equal(4, (await demo.GetFromJsonAsync<JsonElement>("/api/accounts")).GetArrayLength());
        Assert.True((await demo.GetFromJsonAsync<JsonElement>("/api/transactions")).GetArrayLength() > 50);
    }

    [Fact]
    public async Task Users_cannot_see_or_modify_each_others_data()
    {
        var alice = await factory.CreateUserClientAsync();
        var bob = await factory.CreateUserClientAsync();
        var aliceAccount = await CreateAccount(alice, "Cuenta de Alice", 1000);
        var aliceCategory = (await alice.GetFromJsonAsync<JsonElement>("/api/categories"))[0].GetProperty("id").GetInt32();

        // Bob no ve las cuentas de Alice
        Assert.Equal(0, (await bob.GetFromJsonAsync<JsonElement>("/api/accounts")).GetArrayLength());
        // ...ni puede modificarlas o borrarlas
        Assert.Equal(HttpStatusCode.NotFound, (await bob.PutAsJsonAsync($"/api/accounts/{aliceAccount}", new { name = "Hackeada", type = "Corriente", initialBalance = 0 }, Json)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.DeleteAsync($"/api/accounts/{aliceAccount}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.DeleteAsync($"/api/categories/{aliceCategory}")).StatusCode);

        // ...ni apuntar movimientos contra ellas, ni transferirse dinero desde ellas
        var bobAccount = await CreateAccount(bob, "Cuenta de Bob");
        var steal = await bob.PostAsJsonAsync("/api/transactions", new { accountId = aliceAccount, type = "Transferencia", amount = 500m, date = "2026-12-01", targetAccountId = bobAccount }, Json);
        Assert.Equal(HttpStatusCode.BadRequest, steal.StatusCode);
        var intoAlice = await bob.PostAsJsonAsync("/api/transactions", new { accountId = bobAccount, type = "Transferencia", amount = 1m, date = "2026-12-01", targetAccountId = aliceAccount }, Json);
        Assert.Equal(HttpStatusCode.BadRequest, intoAlice.StatusCode);

        Assert.Equal(1000m, await BalanceOf(alice, aliceAccount));
        Assert.Equal("Cuenta de Alice", (await alice.GetFromJsonAsync<JsonElement>("/api/accounts"))[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task Transactions_update_account_balances()
    {
        var c = await factory.CreateUserClientAsync();
        var a = await CreateAccount(c, "Principal", 100);
        var b = await CreateAccount(c, "Hucha");
        var food = await CreateCategory(c, "Comida extra", "Gasto");

        Assert.Equal(HttpStatusCode.Created, (await c.PostAsJsonAsync("/api/transactions", new { accountId = a, type = "Gasto", amount = 30.5m, date = "2026-12-01", categoryId = food, description = "Súper" }, Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await c.PostAsJsonAsync("/api/transactions", new { accountId = a, type = "Transferencia", amount = 50m, date = "2026-12-02", targetAccountId = b }, Json)).StatusCode);

        Assert.Equal(19.5m, await BalanceOf(c, a));
        Assert.Equal(50m, await BalanceOf(c, b));
    }

    [Fact]
    public async Task Invalid_transaction_returns_validation_problem()
    {
        var c = await factory.CreateUserClientAsync();
        var a = await CreateAccount(c, "Val");
        var res = await c.PostAsJsonAsync("/api/transactions", new { accountId = a, type = "Transferencia", amount = 10m, date = "2026-12-01", targetAccountId = a }, Json);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Contains("misma", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Budget_upsert_and_usage()
    {
        var c = await factory.CreateUserClientAsync();
        var a = await CreateAccount(c, "Bud");
        var cat = await CreateCategory(c, "Hobbies", "Gasto");
        await c.PostAsJsonAsync("/api/budgets", new { categoryId = cat, year = 2026, month = 12, limit = 100m }, Json);
        await c.PostAsJsonAsync("/api/budgets", new { categoryId = cat, year = 2026, month = 12, limit = 80m }, Json); // actualiza
        await c.PostAsJsonAsync("/api/transactions", new { accountId = a, type = "Gasto", amount = 70m, date = "2026-12-05", categoryId = cat }, Json);

        var mine = Assert.Single((await c.GetFromJsonAsync<JsonElement>("/api/budgets?year=2026&month=12")).EnumerateArray());
        Assert.Equal(80m, mine.GetProperty("limit").GetDecimal());
        Assert.Equal(70m, mine.GetProperty("spent").GetDecimal());
        Assert.Equal("Aviso", mine.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Goal_contributions_never_go_negative()
    {
        var c = await factory.CreateUserClientAsync();
        var res = await c.PostAsJsonAsync("/api/goals", new { name = "Moto", targetAmount = 1000m, currentAmount = 100m }, Json);
        var id = (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        var up = await (await c.PostAsJsonAsync($"/api/goals/{id}/contribute", new { amount = 150m }, Json)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(250m, up.GetProperty("currentAmount").GetDecimal());
        var down = await (await c.PostAsJsonAsync($"/api/goals/{id}/contribute", new { amount = -999m }, Json)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0m, down.GetProperty("currentAmount").GetDecimal());
    }

    [Fact]
    public async Task Dashboard_and_csv_export_work()
    {
        var c = await factory.CreateUserClientAsync(demoData: true);
        var dash = await c.GetFromJsonAsync<JsonElement>("/api/dashboard");
        Assert.Equal(6, dash.GetProperty("trend").GetArrayLength());
        Assert.Equal(6, dash.GetProperty("netWorthHistory").GetArrayLength());

        var csv = await c.GetAsync("/api/transactions/export.csv");
        Assert.Equal("text/csv", csv.Content.Headers.ContentType?.MediaType);
        Assert.StartsWith("Fecha;Tipo;Importe", (await csv.Content.ReadAsStringAsync()).TrimStart('﻿'));
    }

    [Fact]
    public async Task Deleting_category_keeps_transactions_uncategorized()
    {
        var c = await factory.CreateUserClientAsync();
        var a = await CreateAccount(c, "Del");
        var cat = await CreateCategory(c, "Temporal", "Gasto");
        await c.PostAsJsonAsync("/api/transactions", new { accountId = a, type = "Gasto", amount = 5m, date = "2026-12-03", categoryId = cat, description = "x" }, Json);

        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/categories/{cat}")).StatusCode);
        var t = Assert.Single((await c.GetFromJsonAsync<JsonElement>($"/api/transactions?accountId={a}")).EnumerateArray());
        Assert.Equal(JsonValueKind.Null, t.GetProperty("categoryId").ValueKind);
    }

    [Theory]
    [InlineData("=HYPERLINK(\"x\")", "\"'=HYPERLINK(\"\"x\"\")\"")]
    [InlineData("+34 600", "'+34 600")]
    [InlineData("@SUM(A1)", "'@SUM(A1)")]
    [InlineData("Compra; tienda", "\"Compra; tienda\"")]
    [InlineData("Normal", "Normal")]
    public void Csv_values_are_escaped_against_formula_injection(string input, string expected) =>
        Assert.Equal(expected, TransactionEndpoints.Csv(input));
}
