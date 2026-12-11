using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using static Finanzas.Tests.ApiHelpers;

namespace Finanzas.Tests;

/// <summary>Informe anual, ajustes de cuenta y derechos del RGPD (exportación y borrado).</summary>
public class ReportAndPrivacyApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Annual_report_summarizes_the_year()
    {
        var c = await factory.CreateUserClientAsync();
        var acc = await CreateAccount(c, "Banco");
        var food = await CreateCategory(c, "Comida", "Gasto");
        await c.PostAsJsonAsync("/api/transactions", new { accountId = acc, type = "Ingreso", amount = 1000m, date = "2026-03-01", description = "Sueldo" }, Json);
        await c.PostAsJsonAsync("/api/transactions", new { accountId = acc, type = "Gasto", amount = 250m, date = "2026-03-02", description = "Compra", categoryId = food }, Json);

        var r = await c.GetFromJsonAsync<JsonElement>("/api/reports/annual?year=2026");
        Assert.Equal(1000m, r.GetProperty("totalIncome").GetDecimal());
        Assert.Equal(250m, r.GetProperty("totalExpenses").GetDecimal());
        Assert.Equal(750m, r.GetProperty("net").GetDecimal());
        Assert.Equal(3, r.GetProperty("bestMonth").GetInt32());
        Assert.Equal("Comida", r.GetProperty("categories")[0].GetProperty("name").GetString());

        var years = await c.GetFromJsonAsync<int[]>("/api/reports/years");
        Assert.Contains(2026, years!);
    }

    [Fact]
    public async Task Annual_csv_uses_semicolons_decimal_comma_and_escapes_formulas()
    {
        var c = await factory.CreateUserClientAsync();
        var acc = await CreateAccount(c, "Banco");
        var evil = await CreateCategory(c, "=HYPERLINK(\"x\")", "Gasto");
        await c.PostAsJsonAsync("/api/transactions", new { accountId = acc, type = "Gasto", amount = 12.5m, date = "2026-01-10", categoryId = evil }, Json);

        var res = await c.GetAsync("/api/reports/annual.csv?year=2026");
        Assert.Equal("text/csv", res.Content.Headers.ContentType?.MediaType);
        var csv = Encoding.UTF8.GetString(await res.Content.ReadAsByteArrayAsync()).TrimStart('﻿');
        var lines = csv.Split('\n');
        Assert.StartsWith("Categoría;Ene;", lines[0]);
        // Neutralizado para Excel con ' delante y entre comillas porque contiene comillas.
        Assert.StartsWith("\"'=HYPERLINK(\"\"x\"\")\"", lines[1]);
        Assert.Contains(";12,50;", lines[1]);
    }

    [Fact]
    public async Task Export_contains_all_the_users_data_and_nothing_internal()
    {
        var (c, email, _) = await factory.CreateUserAsync(demoData: true);
        var res = await c.GetAsync("/api/privacy/export");
        Assert.Equal("application/json", res.Content.Headers.ContentType?.MediaType);
        Assert.Contains("attachment", res.Content.Headers.ContentDisposition?.ToString());

        var json = await res.Content.ReadAsStringAsync();
        var data = JsonDocument.Parse(json).RootElement;
        Assert.Equal(email, data.GetProperty("email").GetString());
        Assert.True(data.GetProperty("transactions").GetArrayLength() > 50);
        Assert.True(data.GetProperty("recurringTransactions").GetArrayLength() > 0);
        Assert.DoesNotContain("userId", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("passwordHash", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Deleting_the_account_requires_the_password_and_removes_everything()
    {
        var (c, email, password) = await factory.CreateUserAsync(demoData: true);

        var wrong = await c.PostAsJsonAsync("/api/privacy/delete-account", new { password = "incorrecta" }, Json);
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/api/accounts")).StatusCode);

        var ok = await c.PostAsJsonAsync("/api/privacy/delete-account", new { password }, Json);
        Assert.Equal(HttpStatusCode.NoContent, ok.StatusCode);

        // La sesión se ha cerrado y el usuario ya no puede entrar.
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/accounts")).StatusCode);
        var login = await factory.CreateClient().PostAsJsonAsync("/api/auth/login?useCookies=true", new { email, password });
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }

    [Fact]
    public async Task Password_can_be_changed_with_the_current_one()
    {
        var (c, email, password) = await factory.CreateUserAsync();
        const string newPassword = "Nueva-Clave-2026!";

        var res = await c.PostAsJsonAsync("/api/auth/manage/info", new { oldPassword = password, newPassword });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);

        var anon = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsJsonAsync("/api/auth/login?useCookies=true", new { email, password })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await anon.PostAsJsonAsync("/api/auth/login?useCookies=true", new { email, password = newPassword })).StatusCode);
    }

    [Fact]
    public async Task OpenApi_document_describes_the_new_endpoints()
    {
        var doc = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/openapi/v1.json");
        var paths = doc.GetProperty("paths").EnumerateObject().Select(p => p.Name).ToArray();
        Assert.Contains("/api/recurring", paths);
        Assert.Contains("/api/import/preview", paths);
        Assert.Contains("/api/reports/annual", paths);
        Assert.Contains("/api/privacy/export", paths);
    }
}
