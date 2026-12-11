using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using static Finanzas.Tests.ApiHelpers;

namespace Finanzas.Tests;

/// <summary>Reglas de categorización: CRUD, prueba y aplicación automática.</summary>
public class RuleApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task New_transactions_without_category_are_categorized_by_rules()
    {
        var c = await factory.CreateUserClientAsync();
        var acc = await CreateAccount(c, "Banco");
        var food = await CreateCategory(c, "Comida", "Gasto");
        await ReadCreatedId(await c.PostAsJsonAsync("/api/rules", new { pattern = "mercadona", matchType = "Contiene", categoryId = food }, Json));

        await ReadCreatedId(await c.PostAsJsonAsync("/api/transactions",
            new { accountId = acc, type = "Gasto", amount = 20m, date = Today, description = "COMPRA MERCADONA" }, Json));

        var tx = Assert.Single(await Transactions(c, "MERCADONA"));
        Assert.Equal(food, tx.GetProperty("categoryId").GetInt32());
    }

    [Fact]
    public async Task Editing_a_transaction_to_no_category_is_respected()
    {
        var c = await factory.CreateUserClientAsync();
        var acc = await CreateAccount(c, "Banco");
        var food = await CreateCategory(c, "Comida", "Gasto");
        await ReadCreatedId(await c.PostAsJsonAsync("/api/rules", new { pattern = "lidl", matchType = "Contiene", categoryId = food }, Json));
        var id = await ReadCreatedId(await c.PostAsJsonAsync("/api/transactions",
            new { accountId = acc, type = "Gasto", amount = 5m, date = Today, description = "Lidl" }, Json));

        // Al editar, dejar la categoría vacía es una decisión del usuario: las reglas no la vuelven a poner.
        await c.PutAsJsonAsync($"/api/transactions/{id}", new { accountId = acc, type = "Gasto", amount = 5m, date = Today, description = "Lidl" }, Json);
        Assert.Equal(JsonValueKind.Null, Assert.Single(await Transactions(c, "Lidl")).GetProperty("categoryId").ValueKind);
    }

    [Fact]
    public async Task Apply_categorizes_only_uncategorized_transactions()
    {
        var c = await factory.CreateUserClientAsync();
        var acc = await CreateAccount(c, "Banco");
        var food = await CreateCategory(c, "Comida", "Gasto");
        var other = await CreateCategory(c, "Otros", "Gasto");
        await ReadCreatedId(await c.PostAsJsonAsync("/api/transactions", new { accountId = acc, type = "Gasto", amount = 1m, date = Today, description = "Panadería" }, Json));
        await ReadCreatedId(await c.PostAsJsonAsync("/api/transactions", new { accountId = acc, type = "Gasto", amount = 2m, date = Today, description = "Panadería centro", categoryId = other }, Json));
        await ReadCreatedId(await c.PostAsJsonAsync("/api/rules", new { pattern = "panaderia", matchType = "Contiene", categoryId = food }, Json));

        var result = await (await c.PostAsync("/api/rules/apply", null)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, result.GetProperty("categorized").GetInt32());
        var byAmount = (await Transactions(c, "Panadería")).ToDictionary(t => t.GetProperty("amount").GetDecimal(), t => t.GetProperty("categoryId").GetInt32());
        Assert.Equal(food, byAmount[1m]);
        Assert.Equal(other, byAmount[2m]); // la categoría elegida a mano no se toca
    }

    [Fact]
    public async Task Test_endpoint_reports_which_rule_matches()
    {
        var c = await factory.CreateUserClientAsync();
        var fun = await CreateCategory(c, "Suscripciones", "Gasto");
        var ruleId = await ReadCreatedId(await c.PostAsJsonAsync("/api/rules", new { pattern = "netflix", matchType = "EmpiezaPor", categoryId = fun }, Json));

        var hit = await c.GetFromJsonAsync<JsonElement>("/api/rules/test?description=NETFLIX.COM");
        Assert.Equal(ruleId, hit.GetProperty("ruleId").GetInt32());
        Assert.Equal("Suscripciones", hit.GetProperty("categoryName").GetString());

        var miss = await c.GetFromJsonAsync<JsonElement>("/api/rules/test?description=pago%20netflix");
        Assert.Equal(JsonValueKind.Null, miss.GetProperty("ruleId").ValueKind);
    }

    [Theory]
    [InlineData("", 100)]
    [InlineData("a", 100)]      // demasiado corto: casaría con casi todo
    [InlineData("valido", -1)]  // prioridad fuera de rango
    public async Task Invalid_rules_are_rejected(string pattern, int priority)
    {
        var c = await factory.CreateUserClientAsync();
        var cat = await CreateCategory(c, "Cat", "Gasto");
        var res = await c.PostAsJsonAsync("/api/rules", new { pattern, matchType = "Contiene", categoryId = cat, priority }, Json);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Rules_cannot_point_to_another_users_category()
    {
        var alice = await factory.CreateUserClientAsync();
        var bob = await factory.CreateUserClientAsync();
        var aliceCat = await CreateCategory(alice, "Privada", "Gasto");
        var res = await bob.PostAsJsonAsync("/api/rules", new { pattern = "algo", matchType = "Contiene", categoryId = aliceCat }, Json);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Demo_data_includes_rules_and_recurring_series()
    {
        var c = await factory.CreateUserClientAsync(demoData: true);
        Assert.True((await c.GetFromJsonAsync<JsonElement>("/api/rules")).GetArrayLength() > 10);
        Assert.Equal(5, (await c.GetFromJsonAsync<JsonElement>("/api/recurring")).GetArrayLength());
    }
}
