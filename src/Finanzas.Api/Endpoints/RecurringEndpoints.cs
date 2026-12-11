using Finanzas.Domain;
using Finanzas.Infrastructure;
using Finanzas.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using static Finanzas.Api.Endpoints.EndpointHelpers;

namespace Finanzas.Api.Endpoints;

/// <summary>Series de movimientos recurrentes: <c>/api/recurring</c>.</summary>
public static class RecurringEndpoints
{
    public static RouteGroupBuilder MapRecurring(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/recurring").WithTags("Recurrentes");

        g.MapGet("/", async (FinanzasDbContext db) =>
        {
            var list = await db.RecurringTransactions.AsNoTracking()
                .Include(r => r.Account).Include(r => r.TargetAccount).Include(r => r.Category)
                .OrderByDescending(r => r.Active).ThenBy(r => r.NextDate)
                .ToListAsync();
            return list.Select(ToView);
        }).WithSummary("Lista las series recurrentes, primero las activas");

        g.MapPost("/", async (RecurringInput input, FinanzasDbContext db, RecurringTransactionService generator) =>
        {
            var r = new RecurringTransaction { NextDate = input.StartDate };
            if (await Apply(r, input, db) is { } error) return error;
            db.RecurringTransactions.Add(r);
            await db.SaveChangesAsync();

            // Si la fecha de inicio ya pasó, se generan ahora los movimientos pendientes hasta hoy.
            var created = await generator.GenerateDueAsync(Today, allUsers: false);
            return Results.Created($"/api/recurring/{r.Id}", new { r.Id, generated = created });
        }).WithSummary("Crea una serie y genera los movimientos ya vencidos");

        g.MapPut("/{id:int}", async (int id, RecurringInput input, FinanzasDbContext db) =>
        {
            var r = await db.RecurringTransactions.FirstOrDefaultAsync(x => x.Id == id);
            if (r is null) return Results.NotFound();

            // Si cambia la fecha de inicio o la frecuencia, el calendario se recalcula desde la nueva fecha de inicio,
            // pero nunca hacia atrás de lo ya generado: los movimientos anteriores ya existen.
            var scheduleChanged = r.StartDate != input.StartDate || r.Frequency != input.Frequency;
            if (await Apply(r, input, db) is { } error) return error;
            if (scheduleChanged)
            {
                var next = input.StartDate;
                while (next < r.NextDate && r.LastGeneratedAt is not null) next = RecurrenceSchedule.Next(next, r.Frequency, r.StartDate.Day);
                r.NextDate = next;
            }
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).WithSummary("Edita una serie (no modifica los movimientos ya generados)");

        g.MapPost("/{id:int}/toggle", async (int id, FinanzasDbContext db) =>
        {
            var r = await db.RecurringTransactions.FirstOrDefaultAsync(x => x.Id == id);
            if (r is null) return Results.NotFound();
            r.Active = !r.Active;
            await db.SaveChangesAsync();
            return Results.Ok(new { r.Active });
        }).WithSummary("Pausa o reanuda una serie");

        g.MapDelete("/{id:int}", async (int id, FinanzasDbContext db) =>
        {
            var r = await db.RecurringTransactions.FirstOrDefaultAsync(x => x.Id == id);
            if (r is null) return Results.NotFound();
            db.RecurringTransactions.Remove(r); // los movimientos ya generados se conservan (FK SET NULL)
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).WithSummary("Borra una serie; conserva los movimientos ya generados");

        g.MapPost("/run", async (RecurringTransactionService generator) =>
            new GenerationResult(await generator.GenerateDueAsync(Today, allUsers: false)))
            .WithSummary("Genera ahora los movimientos pendientes del usuario");

        return api;
    }

    private static RecurringView ToView(RecurringTransaction r) => new(
        r.Id, r.Description, r.Type, r.Amount, r.Frequency, r.StartDate, r.EndDate, r.NextDate, r.Active,
        r.AccountId, r.Account!.Name, r.TargetAccountId, r.TargetAccount?.Name,
        r.CategoryId, r.Category?.Name, r.Category?.Color,
        RecurrenceSchedule.Upcoming(r, 3));

    /// <summary>
    /// Valida la entrada y la copia en la entidad. Reutiliza <see cref="TransactionValidator"/> con un movimiento
    /// de prueba, para que una serie nunca pueda generar un movimiento que la API rechazaría.
    /// </summary>
    private static async Task<IResult?> Apply(RecurringTransaction r, RecurringInput input, FinanzasDbContext db)
    {
        if (!await db.Accounts.AnyAsync(a => a.Id == input.AccountId)) return Invalid("La cuenta no existe.");
        if (input.TargetAccountId is int target && !await db.Accounts.AnyAsync(a => a.Id == target))
            return Invalid("La cuenta de destino no existe.");
        Category? category = null;
        if (input.CategoryId is int cid && (category = await db.Categories.FirstOrDefaultAsync(c => c.Id == cid)) is null)
            return Invalid("La categoría no existe.");
        if (string.IsNullOrWhiteSpace(input.Description)) return Invalid("La descripción es obligatoria.");
        if (input.Amount > 1_000_000_000m) return Invalid("Importe fuera de rango.");
        if (input.StartDate.Year is < 2000 or > 2100) return Invalid("Fecha de inicio no válida.");
        if (input.EndDate is { } end && end < input.StartDate) return Invalid("La fecha de fin no puede ser anterior a la de inicio.");

        var probe = new Transaction
        {
            AccountId = input.AccountId, TargetAccountId = input.TargetAccountId, CategoryId = input.CategoryId,
            Type = input.Type, Amount = Math.Round(input.Amount, 2), Description = input.Description.Trim()
        };
        if (TransactionValidator.Validate(probe, category) is { Count: > 0 } errors) return Invalid([.. errors]);

        r.AccountId = probe.AccountId; r.TargetAccountId = probe.TargetAccountId; r.CategoryId = probe.CategoryId;
        r.Type = probe.Type; r.Amount = probe.Amount; r.Description = probe.Description;
        r.Frequency = input.Frequency; r.StartDate = input.StartDate; r.EndDate = input.EndDate;
        return null;
    }
}
