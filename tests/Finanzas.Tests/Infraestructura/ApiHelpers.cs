using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Finanzas.Tests;

/// <summary>Atajos para preparar datos en los tests de API sin repetir el mismo código en cada prueba.</summary>
public static class ApiHelpers
{
    /// <summary>Mismas opciones JSON que la API: camelCase y enumerados como texto.</summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    /// <summary>Lee el <c>id</c> de una respuesta 201 Created.</summary>
    public static async Task<int> ReadCreatedId(HttpResponseMessage res)
    {
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        return (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    public static async Task<int> CreateAccount(HttpClient c, string name, decimal initial = 0) =>
        await ReadCreatedId(await c.PostAsJsonAsync("/api/accounts", new { name, type = "Corriente", initialBalance = initial }, Json));

    public static async Task<int> CreateCategory(HttpClient c, string name, string kind) =>
        await ReadCreatedId(await c.PostAsJsonAsync("/api/categories", new { name, kind }, Json));

    /// <summary>Saldo actual de una cuenta según GET /api/accounts.</summary>
    public static async Task<decimal> BalanceOf(HttpClient c, int accountId)
    {
        var accounts = await c.GetFromJsonAsync<JsonElement>("/api/accounts");
        return accounts.EnumerateArray().Single(a => a.GetProperty("id").GetInt32() == accountId).GetProperty("balance").GetDecimal();
    }

    /// <summary>Movimientos del usuario (GET /api/transactions), opcionalmente filtrados por texto.</summary>
    public static async Task<JsonElement[]> Transactions(HttpClient c, string? q = null) =>
        (await c.GetFromJsonAsync<JsonElement>("/api/transactions" + (q is null ? "" : $"?q={Uri.EscapeDataString(q)}")))
        .EnumerateArray().ToArray();

    /// <summary>Hoy en formato ISO, igual que lo usa la API.</summary>
    public static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);
}
