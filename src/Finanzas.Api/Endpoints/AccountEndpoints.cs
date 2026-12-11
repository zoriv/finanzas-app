using Finanzas.Domain;
using Finanzas.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Finanzas.Api.Endpoints.EndpointHelpers;

namespace Finanzas.Api.Endpoints;

/// <summary>Cuentas del usuario: <c>/api/accounts</c>.</summary>
/// <remarks>
/// <list type="bullet">
/// <item><c>GET /</c>: cuentas con su saldo actual y la fecha de último uso.</item>
/// <item><c>POST /</c>: crea una cuenta (nombre obligatorio, moneda ISO de 3 letras, EUR por defecto).</item>
/// <item><c>PUT /{id}</c>: edita o archiva/reactiva una cuenta.</item>
/// <item><c>DELETE /{id}</c>: borra la cuenta y, en cascada, todos sus movimientos.</item>
/// </list>
/// </remarks>
public static class AccountEndpoints
{
    public static RouteGroupBuilder MapAccounts(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/accounts").WithTags("Cuentas");

        g.MapGet("/", async (FinanzasDbContext db) =>
        {
            var txs = await db.Transactions.AsNoTracking().ToListAsync();
            var accounts = await db.Accounts.AsNoTracking().OrderBy(a => a.Id).ToListAsync();
            return accounts.Select(a => a.ToView(txs));
        });

        g.MapPost("/", async (AccountInput input, FinanzasDbContext db) =>
        {
            if (Validate(input) is { } error) return error;
            var a = new Account { Name = input.Name.Trim(), Type = input.Type, Currency = NormCurrency(input.Currency), InitialBalance = input.InitialBalance };
            db.Accounts.Add(a);
            await db.SaveChangesAsync();
            return Results.Created($"/api/accounts/{a.Id}", a.ToView([]));
        });

        g.MapPut("/{id:int}", async (int id, AccountInput input, FinanzasDbContext db) =>
        {
            var a = await db.Accounts.FirstOrDefaultAsync(x => x.Id == id);
            if (a is null) return Results.NotFound();
            if (Validate(input) is { } error) return error;
            a.Name = input.Name.Trim(); a.Type = input.Type; a.Currency = NormCurrency(input.Currency);
            a.InitialBalance = input.InitialBalance; a.Archived = input.Archived;
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        g.MapDelete("/{id:int}", async (int id, FinanzasDbContext db) =>
        {
            var a = await db.Accounts.FirstOrDefaultAsync(x => x.Id == id);
            if (a is null) return Results.NotFound();
            db.Accounts.Remove(a);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        return api;
    }

    private static IResult? Validate(AccountInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Name)) return Invalid("El nombre es obligatorio.");
        if (input.Name.Trim().Length > 80) return Invalid("El nombre no puede superar 80 caracteres.");
        if (Math.Abs(input.InitialBalance) > 1_000_000_000m) return Invalid("Saldo inicial fuera de rango.");
        return null;
    }

    private static string NormCurrency(string? c)
    {
        var s = string.IsNullOrWhiteSpace(c) ? "EUR" : c.Trim().ToUpperInvariant();
        return s.Length > 3 ? s[..3] : s;
    }
}
