using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using static Finanzas.Tests.ApiHelpers;

namespace Finanzas.Tests;

/// <summary>Paginación por cursor de movimientos y registro de actividad.</summary>
public class PaginationAndActivityTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static Task<HttpResponseMessage> AddTx(HttpClient c, int accountId, string type, decimal amount, DateOnly date, string description) =>
        c.PostAsJsonAsync("/api/transactions", new { accountId, type, amount, date, description }, Json);

    private static async Task<JsonElement> Page(HttpClient c, string query) =>
        await c.GetFromJsonAsync<JsonElement>("/api/transactions/page?" + query);

    [Fact]
    public async Task Pages_cover_every_movement_once_in_order_and_totals_use_the_whole_filter()
    {
        var (c, _, _) = await factory.CreateUserAsync();
        var acc = await CreateAccount(c, "Principal");
        // 7 movimientos, dos de ellos el mismo día: el desempate por Id tiene que funcionar.
        var day = new DateOnly(2026, 3, 1);
        for (var i = 0; i < 6; i++) Assert.Equal(HttpStatusCode.Created, (await AddTx(c, acc, "Gasto", 10 + i, day.AddDays(i % 4), $"gasto {i}")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await AddTx(c, acc, "Ingreso", 500, day, "nómina")).StatusCode);

        var seen = new List<int>();
        string? cursor = null;
        var pages = 0;
        do
        {
            var page = await Page(c, "size=3" + (cursor is null ? "" : $"&cursor={cursor}"));
            Assert.Equal(7, page.GetProperty("total").GetInt32());
            Assert.Equal(500m, page.GetProperty("totalIncome").GetDecimal());
            Assert.Equal(10m + 11 + 12 + 13 + 14 + 15, page.GetProperty("totalExpenses").GetDecimal());
            seen.AddRange(page.GetProperty("items").EnumerateArray().Select(x => x.GetProperty("id").GetInt32()));
            cursor = page.GetProperty("nextCursor").ValueKind == JsonValueKind.Null ? null : page.GetProperty("nextCursor").GetString();
            pages++;
        } while (cursor is not null);

        Assert.Equal(3, pages);                       // 3 + 3 + 1
        Assert.Equal(7, seen.Distinct().Count());     // ninguno repetido ni perdido
        var all = await Transactions(c);              // el listado clásico usa el mismo orden
        Assert.Equal(all.Select(x => x.GetProperty("id").GetInt32()), seen);
    }

    [Fact]
    public async Task Pagination_respects_filters_and_rejects_bad_cursors()
    {
        var (c, _, _) = await factory.CreateUserAsync();
        var acc = await CreateAccount(c, "Principal");
        await AddTx(c, acc, "Gasto", 5, Today, "café");
        await AddTx(c, acc, "Gasto", 7, Today, "otro café");
        await AddTx(c, acc, "Gasto", 50, Today, "gasolina");

        var page = await Page(c, "q=caf&size=1");
        Assert.Equal(2, page.GetProperty("total").GetInt32());
        Assert.Single(page.GetProperty("items").EnumerateArray());
        Assert.Equal(12m, page.GetProperty("totalExpenses").GetDecimal());

        foreach (var bad in new[] { "abc", "20261301-5", "20260101-0", "20260101-x", "2026-01-01-3" })
            Assert.Equal(HttpStatusCode.BadRequest, (await c.GetAsync($"/api/transactions/page?cursor={bad}")).StatusCode);
    }

    [Fact]
    public async Task Activity_log_records_creations_changes_and_deletions_in_spanish()
    {
        var (c, _, _) = await factory.CreateUserAsync();
        var acc = await CreateAccount(c, "Cuenta diaria");
        var txId = await ReadCreatedId(await AddTx(c, acc, "Gasto", 10, new DateOnly(2026, 5, 4), "Panadería"));
        var tx = (await Transactions(c)).Single(x => x.GetProperty("id").GetInt32() == txId);

        // Solo cambia el importe: la entrada tiene que decir exactamente eso.
        Assert.Equal(HttpStatusCode.NoContent, (await c.PutAsJsonAsync($"/api/transactions/{txId}", new
        {
            accountId = acc, type = "Gasto", amount = 12.5m, date = new DateOnly(2026, 5, 4), description = "Panadería",
            categoryId = tx.GetProperty("categoryId").ValueKind == JsonValueKind.Null ? (int?)null : tx.GetProperty("categoryId").GetInt32(),
        }, Json)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/transactions/{txId}")).StatusCode);

        var items = (await c.GetFromJsonAsync<JsonElement>("/api/activity")).GetProperty("items").EnumerateArray().ToArray();
        string Summary(string action, string type) => items.First(x =>
            x.GetProperty("action").GetString() == action && x.GetProperty("entityType").GetString() == type).GetProperty("summary").GetString()!;

        Assert.Contains("«Cuenta diaria»", Summary("Creado", "Cuenta"));
        Assert.Contains("«Panadería» (10,00 €)", Summary("Creado", "Movimiento"));
        Assert.Contains("Importe: 10,00 € → 12,50 €", Summary("Modificado", "Movimiento"));
        Assert.DoesNotContain("Descripción", Summary("Modificado", "Movimiento")); // no cambió
        Assert.Contains("«Panadería» (12,50 €)", Summary("Borrado", "Movimiento"));
        Assert.Equal("Borrado", items[0].GetProperty("action").GetString()); // lo más reciente primero
        Assert.All(items, x => Assert.False(x.GetProperty("automatic").GetBoolean()));

        // Filtro por tipo.
        var accounts = (await c.GetFromJsonAsync<JsonElement>("/api/activity?type=Cuenta")).GetProperty("items").EnumerateArray();
        Assert.All(accounts, x => Assert.Equal("Cuenta", x.GetProperty("entityType").GetString()));

        // Cada usuario ve solo su historial (el otro tiene el suyo: el alta crea sus categorías por defecto).
        var (other, _, _) = await factory.CreateUserAsync();
        var otherItems = (await other.GetFromJsonAsync<JsonElement>("/api/activity")).GetProperty("items").EnumerateArray().ToArray();
        Assert.DoesNotContain(otherItems, x => x.GetProperty("summary").GetString()!.Contains("Panadería")
            || x.GetProperty("summary").GetString()!.Contains("Cuenta diaria"));
        Assert.All(otherItems, x => Assert.Equal("Categoría", x.GetProperty("entityType").GetString()));
    }

    [Fact]
    public async Task Bulk_changes_are_summarized_paginated_and_exported()
    {
        var (c, _, _) = await factory.CreateUserAsync();
        // El alta con datos de ejemplo crea decenas de registros en un solo guardado.
        Assert.True((await c.PostAsJsonAsync("/api/onboarding", new { demoData = true })).IsSuccessStatusCode);

        var first = await c.GetFromJsonAsync<JsonElement>("/api/activity?size=2");
        Assert.Equal(2, first.GetProperty("items").GetArrayLength());
        var all = new List<JsonElement>(first.GetProperty("items").EnumerateArray());
        var before = first.GetProperty("nextBefore");
        while (before.ValueKind != JsonValueKind.Null)
        {
            var page = await c.GetFromJsonAsync<JsonElement>($"/api/activity?size=2&before={before.GetInt64()}");
            all.AddRange(page.GetProperty("items").EnumerateArray());
            before = page.GetProperty("nextBefore");
        }
        Assert.Equal(all.Count, all.Select(x => x.GetProperty("id").GetInt64()).Distinct().Count());
        // Los movimientos de ejemplo aparecen resumidos en una entrada, no uno a uno.
        Assert.Contains(all, x => x.GetProperty("summary").GetString()!.EndsWith("movimientos creados a la vez"));
        Assert.True(all.Count(x => x.GetProperty("entityType").GetString() == "Movimiento") < AuditTrailLimit);

        var export = await c.GetFromJsonAsync<JsonElement>("/api/privacy/export");
        Assert.Equal(all.Count, export.GetProperty("activityLog").GetArrayLength());
    }

    /// <summary>Con el resumen, los movimientos de ejemplo no generan más entradas que el umbral de agrupación.</summary>
    private const int AuditTrailLimit = Finanzas.Infrastructure.Auditing.AuditTrail.SummarizeFrom;
}
