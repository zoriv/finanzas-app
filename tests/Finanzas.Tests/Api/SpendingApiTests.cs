using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using static Finanzas.Tests.ApiHelpers;

namespace Finanzas.Tests;

/// <summary>Gasto diario y acumulado, último uso de las cuentas y mensajes de error en español.</summary>
public class SpendingApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Monthly_spending_returns_cumulative_days_budget_and_total_for_a_past_month()
    {
        var c = await factory.CreateUserClientAsync();
        var acc = await CreateAccount(c, "Banco");
        var food = await CreateCategory(c, "Comida", "Gasto");
        await c.PostAsJsonAsync("/api/budgets", new { categoryId = food, year = 2025, month = 2, limit = 200m }, Json);
        await c.PostAsJsonAsync("/api/transactions", new { accountId = acc, type = "Gasto", amount = 50m, date = "2025-02-03", categoryId = food }, Json);
        await c.PostAsJsonAsync("/api/transactions", new { accountId = acc, type = "Gasto", amount = 30m, date = "2025-02-20" }, Json);

        var g = await c.GetFromJsonAsync<JsonElement>("/api/spending/monthly?year=2025&month=2");
        Assert.Equal(28, g.GetProperty("days").GetArrayLength()); // mes pasado: todos los días
        Assert.Equal(200m, g.GetProperty("totalBudget").GetDecimal());
        Assert.Equal(80m, g.GetProperty("totalExpenses").GetDecimal());
        Assert.Equal(80m, g.GetProperty("projectedExpenses").GetDecimal()); // mes cerrado: proyección = total
        Assert.Equal(50m, g.GetProperty("days")[5].GetProperty("cumulative").GetDecimal());
    }

    [Fact]
    public async Task Current_month_stops_at_today_and_dashboard_has_last_seven_days()
    {
        var c = await factory.CreateUserClientAsync();
        var acc = await CreateAccount(c, "Banco");
        await c.PostAsJsonAsync("/api/transactions", new { accountId = acc, type = "Gasto", amount = 12m, date = Today }, Json);

        var g = await c.GetFromJsonAsync<JsonElement>("/api/spending/monthly");
        Assert.Equal(Today.Day, g.GetProperty("days").GetArrayLength());

        var dash = await c.GetFromJsonAsync<JsonElement>("/api/dashboard");
        var last7 = dash.GetProperty("lastSevenDays").EnumerateArray().ToArray();
        Assert.Equal(7, last7.Length);
        Assert.Equal(12m, last7[^1].GetProperty("expenses").GetDecimal());

        var account = (await c.GetFromJsonAsync<JsonElement>("/api/accounts")).EnumerateArray().Single();
        Assert.Equal(Today, DateOnly.Parse(account.GetProperty("lastUsed").GetString()!));
    }

    [Fact]
    public async Task Error_responses_have_spanish_titles()
    {
        var c = await factory.CreateUserClientAsync();

        var invalid = await (await c.PostAsJsonAsync("/api/accounts", new { name = "", type = "Corriente" }, Json)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Hay datos que no son válidos.", invalid.GetProperty("title").GetString());

        var missing = await c.DeleteAsync("/api/goals/999999");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        var body = await missing.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("No se ha encontrado el recurso.", body.GetProperty("title").GetString());
    }
}
