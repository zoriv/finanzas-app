using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using static Finanzas.Tests.ApiHelpers;

namespace Finanzas.Tests;

/// <summary>Importación de extractos CSV: vista previa, confirmación y duplicados.</summary>
public class ImportApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Csv = "Fecha;Concepto;Importe\n01/12/2026;COMPRA MERCADONA;-54,30\n02/12/2026;Nómina diciembre;2.450,00\n03/12/2026;Cine;-9,50\n";

    private static async Task<JsonElement> Preview(HttpClient c, int acc, string content = Csv) =>
        await (await c.PostAsJsonAsync("/api/import/preview", new { accountId = acc, content }, Json)).Content.ReadFromJsonAsync<JsonElement>();

    private static object[] RowsFrom(JsonElement preview) =>
        preview.GetProperty("rows").EnumerateArray().Select(r => (object)new
        {
            date = r.GetProperty("date").GetString(),
            description = r.GetProperty("description").GetString(),
            amount = r.GetProperty("amount").GetDecimal(),
            categoryId = r.GetProperty("suggestedCategoryId").ValueKind == JsonValueKind.Number ? r.GetProperty("suggestedCategoryId").GetInt32() : (int?)null
        }).ToArray();

    [Fact]
    public async Task Preview_parses_rows_and_suggests_categories_without_saving()
    {
        var c = await factory.CreateUserClientAsync();
        var acc = await CreateAccount(c, "Banco");
        var food = await CreateCategory(c, "Comida", "Gasto");
        await ReadCreatedId(await c.PostAsJsonAsync("/api/rules", new { pattern = "mercadona", matchType = "Contiene", categoryId = food }, Json));

        var p = await Preview(c, acc);
        var rows = p.GetProperty("rows").EnumerateArray().ToArray();
        Assert.Equal(3, rows.Length);
        Assert.Equal(food, rows[0].GetProperty("suggestedCategoryId").GetInt32());
        Assert.Equal("Ingreso", rows[1].GetProperty("type").GetString());
        Assert.All(rows, r => Assert.False(r.GetProperty("duplicate").GetBoolean()));
        Assert.Empty(await Transactions(c)); // la vista previa no guarda nada
    }

    [Fact]
    public async Task Confirm_imports_rows_and_reimporting_the_same_file_skips_duplicates()
    {
        var c = await factory.CreateUserClientAsync();
        var acc = await CreateAccount(c, "Banco", 100);
        var rows = RowsFrom(await Preview(c, acc));

        var first = await (await c.PostAsJsonAsync("/api/import/confirm", new { accountId = acc, rows }, Json)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(3, first.GetProperty("created").GetInt32());
        Assert.Equal(100 - 54.30m + 2450 - 9.50m, await BalanceOf(c, acc));

        var preview2 = await Preview(c, acc);
        Assert.All(preview2.GetProperty("rows").EnumerateArray(), r => Assert.True(r.GetProperty("duplicate").GetBoolean()));

        var second = await (await c.PostAsJsonAsync("/api/import/confirm", new { accountId = acc, rows }, Json)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, second.GetProperty("created").GetInt32());
        Assert.Equal(3, second.GetProperty("skippedDuplicates").GetInt32());
    }

    [Fact]
    public async Task A_category_of_the_wrong_kind_is_dropped_instead_of_failing()
    {
        var c = await factory.CreateUserClientAsync();
        var acc = await CreateAccount(c, "Banco");
        var expenseCat = await CreateCategory(c, "Gasto varios", "Gasto");
        var rows = new[] { new { date = "2026-12-05", description = "Devolución", amount = 20m, categoryId = (int?)expenseCat } };

        await c.PostAsJsonAsync("/api/import/confirm", new { accountId = acc, rows }, Json);
        var tx = Assert.Single(await Transactions(c, "Devolución"));
        Assert.Equal(JsonValueKind.Null, tx.GetProperty("categoryId").ValueKind);
    }

    [Fact]
    public async Task Preview_reports_missing_columns_as_a_validation_error()
    {
        var c = await factory.CreateUserClientAsync();
        var acc = await CreateAccount(c, "Banco");
        var res = await c.PostAsJsonAsync("/api/import/preview", new { accountId = acc, content = "Uno;Dos\n1;2\n" }, Json);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Cannot_import_into_another_users_account()
    {
        var alice = await factory.CreateUserClientAsync();
        var bob = await factory.CreateUserClientAsync();
        var aliceAcc = await CreateAccount(alice, "Alice");

        Assert.Equal(HttpStatusCode.BadRequest, (await bob.PostAsJsonAsync("/api/import/preview", new { accountId = aliceAcc, content = Csv }, Json)).StatusCode);
        var rows = new[] { new { date = "2026-12-01", description = "x", amount = -1m, categoryId = (int?)null } };
        Assert.Equal(HttpStatusCode.BadRequest, (await bob.PostAsJsonAsync("/api/import/confirm", new { accountId = aliceAcc, rows }, Json)).StatusCode);
        Assert.Empty(await Transactions(alice));
    }
}
