using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Finanzas.Infrastructure;
using Finanzas.Infrastructure.Services;
using Microsoft.Extensions.DependencyInjection;
using static Finanzas.Tests.ApiHelpers;

namespace Finanzas.Tests;

/// <summary>Series recurrentes: creación, generación de movimientos y aislamiento entre usuarios.</summary>
public class RecurringApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static object Series(int accountId, DateOnly start, string description = "Gimnasio", string frequency = "Mensual", DateOnly? end = null) =>
        new { accountId, type = "Gasto", amount = 35m, description, frequency, startDate = start, endDate = end };

    [Fact]
    public async Task Creating_a_series_with_a_past_start_generates_the_overdue_transactions()
    {
        var c = await factory.CreateUserClientAsync();
        var acc = await CreateAccount(c, "Banco", 1000);
        var start = Today.AddMonths(-2);

        var res = await c.PostAsJsonAsync("/api/recurring", Series(acc, start), Json);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        Assert.Equal(3, body.GetProperty("generated").GetInt32()); // hace 2 meses, hace 1 y hoy

        var generated = await Transactions(c, "Gimnasio");
        Assert.Equal(3, generated.Length);
        Assert.All(generated, t => Assert.Equal(body.GetProperty("id").GetInt32(), t.GetProperty("recurringTransactionId").GetInt32()));
        Assert.Equal(1000 - 3 * 35m, await BalanceOf(c, acc));

        // Volver a ejecutar no duplica nada: la siguiente fecha ya es futura.
        var again = await (await c.PostAsync("/api/recurring/run", null)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, again.GetProperty("created").GetInt32());
    }

    [Fact]
    public async Task List_shows_the_next_dates_and_toggle_pauses_the_series()
    {
        var c = await factory.CreateUserClientAsync();
        var acc = await CreateAccount(c, "Banco");
        var id = await ReadCreatedId(await c.PostAsJsonAsync("/api/recurring", Series(acc, Today.AddDays(3)), Json));

        var item = (await c.GetFromJsonAsync<JsonElement>("/api/recurring")).EnumerateArray().Single();
        Assert.Equal(3, item.GetProperty("nextDates").GetArrayLength());
        Assert.Equal(Today.AddDays(3), DateOnly.Parse(item.GetProperty("nextDate").GetString()!));

        var toggled = await (await c.PostAsync($"/api/recurring/{id}/toggle", null)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(toggled.GetProperty("active").GetBoolean());
    }

    [Fact]
    public async Task Deleting_a_series_keeps_the_transactions_it_generated()
    {
        var c = await factory.CreateUserClientAsync();
        var acc = await CreateAccount(c, "Banco");
        var id = await ReadCreatedId(await c.PostAsJsonAsync("/api/recurring", Series(acc, Today, "Seguro"), Json));

        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/recurring/{id}")).StatusCode);
        var tx = Assert.Single(await Transactions(c, "Seguro"));
        Assert.Equal(JsonValueKind.Null, tx.GetProperty("recurringTransactionId").ValueKind);
    }

    [Theory]
    [InlineData("Transferencia", null)]   // transferencia sin cuenta destino
    [InlineData("Gasto", "2020-01-01")]   // fecha de fin anterior a la de inicio
    public async Task Invalid_series_are_rejected(string type, string? end)
    {
        var c = await factory.CreateUserClientAsync();
        var acc = await CreateAccount(c, "Banco");
        var res = await c.PostAsJsonAsync("/api/recurring",
            new { accountId = acc, type, amount = 10m, description = "x", frequency = "Mensual", startDate = Today, endDate = end }, Json);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Users_cannot_see_or_use_other_users_series_or_accounts()
    {
        var alice = await factory.CreateUserClientAsync();
        var bob = await factory.CreateUserClientAsync();
        var aliceAcc = await CreateAccount(alice, "Cuenta Alice");
        var aliceSeries = await ReadCreatedId(await alice.PostAsJsonAsync("/api/recurring", Series(aliceAcc, Today.AddDays(1)), Json));

        Assert.Empty((await bob.GetFromJsonAsync<JsonElement>("/api/recurring")).EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await bob.DeleteAsync($"/api/recurring/{aliceSeries}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await bob.PostAsJsonAsync("/api/recurring", Series(aliceAcc, Today), Json)).StatusCode);
    }

    [Fact]
    public async Task Background_generation_processes_every_user_and_finishes_series_past_their_end()
    {
        var c = await factory.CreateUserClientAsync();
        var acc = await CreateAccount(c, "Banco");
        // Serie semanal que empezó hace 3 semanas y terminó hace 1: debe generar 3 movimientos y quedar inactiva.
        await ReadCreatedId(await c.PostAsJsonAsync("/api/recurring",
            Series(acc, Today.AddDays(-21), "Clase semanal", "Semanal", Today.AddDays(-7)), Json));

        // Lo mismo que hace la tarea en segundo plano (sin usuario en sesión, para todos los usuarios).
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<RecurringTransactionService>().GenerateDueAsync(Today, allUsers: true);

        Assert.Equal(3, (await Transactions(c, "Clase semanal")).Length);
        var item = (await c.GetFromJsonAsync<JsonElement>("/api/recurring")).EnumerateArray().Single();
        Assert.False(item.GetProperty("active").GetBoolean());
    }

    [Fact]
    public async Task Dashboard_lists_upcoming_recurring_items()
    {
        var c = await factory.CreateUserClientAsync();
        var acc = await CreateAccount(c, "Banco");
        await ReadCreatedId(await c.PostAsJsonAsync("/api/recurring", Series(acc, Today.AddDays(5), "Streaming"), Json));

        var dash = await c.GetFromJsonAsync<JsonElement>("/api/dashboard");
        var upcoming = Assert.Single(dash.GetProperty("upcoming").EnumerateArray());
        Assert.Equal("Streaming", upcoming.GetProperty("description").GetString());
    }
}
