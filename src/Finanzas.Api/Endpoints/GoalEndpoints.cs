using Finanzas.Domain;
using Finanzas.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Finanzas.Api.Endpoints.EndpointHelpers;

namespace Finanzas.Api.Endpoints;

/// <summary>Metas de ahorro: <c>/api/goals</c>.</summary>
/// <remarks>
/// <list type="bullet">
/// <item><c>GET /</c>: metas con progreso y ahorro mensual necesario para cumplir la fecha límite.</item>
/// <item><c>POST /</c>: crea una meta.</item>
/// <item><c>POST /{id}/contribute</c>: aporta (importe positivo) o retira (negativo); el saldo nunca baja de 0.</item>
/// <item><c>DELETE /{id}</c>: borra una meta.</item>
/// </list>
/// </remarks>
public static class GoalEndpoints
{
    public static RouteGroupBuilder MapGoals(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/goals").WithTags("Metas");

        g.MapGet("/", async (FinanzasDbContext db) =>
            (await db.SavingsGoals.AsNoTracking().OrderBy(x => x.Id).ToListAsync()).Select(x => x.ToView(Today)));

        g.MapPost("/", async (GoalInput input, FinanzasDbContext db) =>
        {
            if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Trim().Length > 80)
                return Invalid("Indica un nombre de hasta 80 caracteres.");
            if (input.TargetAmount <= 0 || input.CurrentAmount < 0 || input.TargetAmount > 1_000_000_000m)
                return Invalid("El objetivo debe ser positivo y el importe actual no negativo.");

            var goal = new SavingsGoal { Name = input.Name.Trim(), TargetAmount = input.TargetAmount, CurrentAmount = input.CurrentAmount, Deadline = input.Deadline };
            db.SavingsGoals.Add(goal);
            await db.SaveChangesAsync();
            return Results.Created($"/api/goals/{goal.Id}", goal.ToView(Today));
        });

        g.MapPost("/{id:int}/contribute", async (int id, ContributionInput input, FinanzasDbContext db) =>
        {
            var goal = await db.SavingsGoals.FirstOrDefaultAsync(x => x.Id == id);
            if (goal is null) return Results.NotFound();
            if (input.Amount == 0 || Math.Abs(input.Amount) > 1_000_000_000m) return Invalid("Importe no válido.");
            goal.CurrentAmount = Math.Max(0, goal.CurrentAmount + input.Amount);
            await db.SaveChangesAsync();
            return Results.Ok(goal.ToView(Today));
        });

        g.MapDelete("/{id:int}", async (int id, FinanzasDbContext db) =>
        {
            var goal = await db.SavingsGoals.FirstOrDefaultAsync(x => x.Id == id);
            if (goal is null) return Results.NotFound();
            db.SavingsGoals.Remove(goal);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        return api;
    }
}
