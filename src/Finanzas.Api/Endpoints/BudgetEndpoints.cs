using Finanzas.Domain;
using Finanzas.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Finanzas.Api.Endpoints.EndpointHelpers;

namespace Finanzas.Api.Endpoints;

/// <summary>Presupuestos mensuales por categoría: <c>/api/budgets</c>.</summary>
/// <remarks>
/// <list type="bullet">
/// <item><c>GET /?year&amp;month</c>: uso de cada presupuesto del mes (gastado, restante, estado).</item>
/// <item><c>POST /</c>: crea o actualiza (upsert) el límite de una categoría de gasto en un mes.</item>
/// <item><c>POST /copy-previous</c>: copia al mes indicado los presupuestos del mes anterior que aún no existan.</item>
/// <item><c>DELETE /{id}</c>: borra un presupuesto.</item>
/// </list>
/// </remarks>
public static class BudgetEndpoints
{
    public static RouteGroupBuilder MapBudgets(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/budgets").WithTags("Presupuestos");

        g.MapGet("/", async (FinanzasDbContext db, int? year, int? month) =>
        {
            var (y, m) = YearMonth(year, month);
            return FinanceCalculator.BudgetUsages(
                await db.Budgets.AsNoTracking().Where(b => b.Year == y && b.Month == m).ToListAsync(),
                await db.Transactions.AsNoTracking().ToListAsync(),
                await db.Categories.AsNoTracking().ToListAsync(), y, m);
        });

        g.MapPost("/", async (BudgetInput input, FinanzasDbContext db) =>
        {
            if (input.Limit <= 0 || input.Limit > 1_000_000_000m) return Invalid("El límite debe ser mayor que cero.");
            if (input.Month is < 1 or > 12 || input.Year is < 2000 or > 2100) return Invalid("Mes no válido.");
            var cat = await db.Categories.FirstOrDefaultAsync(c => c.Id == input.CategoryId);
            if (cat is null || cat.Kind != CategoryKind.Gasto) return Invalid("Elige una categoría de gasto.");

            var b = await db.Budgets.FirstOrDefaultAsync(x => x.CategoryId == input.CategoryId && x.Year == input.Year && x.Month == input.Month);
            if (b is null) db.Budgets.Add(b = new Budget { CategoryId = input.CategoryId, Year = input.Year, Month = input.Month });
            b.Limit = input.Limit;
            await db.SaveChangesAsync();
            return Results.Ok(new { b.Id });
        });

        g.MapPost("/copy-previous", async (FinanzasDbContext db, int? year, int? month) =>
        {
            var (y, m) = YearMonth(year, month);
            var prev = new DateOnly(y, m, 1).AddMonths(-1);
            var existing = await db.Budgets.Where(b => b.Year == y && b.Month == m).Select(b => b.CategoryId).ToListAsync();
            var toCopy = await db.Budgets.Where(b => b.Year == prev.Year && b.Month == prev.Month && !existing.Contains(b.CategoryId)).ToListAsync();
            db.Budgets.AddRange(toCopy.Select(b => new Budget { CategoryId = b.CategoryId, Year = y, Month = m, Limit = b.Limit }));
            await db.SaveChangesAsync();
            return Results.Ok(new { copied = toCopy.Count });
        });

        g.MapDelete("/{id:int}", async (int id, FinanzasDbContext db) =>
        {
            var b = await db.Budgets.FirstOrDefaultAsync(x => x.Id == id);
            if (b is null) return Results.NotFound();
            db.Budgets.Remove(b);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        return api;
    }
}
