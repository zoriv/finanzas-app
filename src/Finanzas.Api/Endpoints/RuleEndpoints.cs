using Finanzas.Domain;
using Finanzas.Infrastructure;
using Finanzas.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using static Finanzas.Api.Endpoints.EndpointHelpers;

namespace Finanzas.Api.Endpoints;

/// <summary>Reglas de categorización automática: <c>/api/rules</c>.</summary>
public static class RuleEndpoints
{
    public static RouteGroupBuilder MapRules(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/rules").WithTags("Reglas");

        g.MapGet("/", async (FinanzasDbContext db) =>
            (await db.CategoryRules.AsNoTracking().Include(r => r.Category)
                .OrderBy(r => r.Priority).ThenBy(r => r.Pattern).ToListAsync())
            .Select(r => new RuleView(r.Id, r.Pattern, r.MatchType, r.CategoryId, r.Category!.Name,
                r.Category.Kind, r.Category.Color, r.Priority, r.Enabled)))
            .WithSummary("Lista las reglas en orden de evaluación");

        g.MapPost("/", async (RuleInput input, FinanzasDbContext db) =>
        {
            var rule = new CategoryRule { Pattern = "" };
            if (await Apply(rule, input, db) is { } error) return error;
            db.CategoryRules.Add(rule);
            await db.SaveChangesAsync();
            return Results.Created($"/api/rules/{rule.Id}", new { rule.Id });
        }).WithSummary("Crea una regla");

        g.MapPut("/{id:int}", async (int id, RuleInput input, FinanzasDbContext db) =>
        {
            var rule = await db.CategoryRules.FirstOrDefaultAsync(r => r.Id == id);
            if (rule is null) return Results.NotFound();
            if (await Apply(rule, input, db) is { } error) return error;
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).WithSummary("Edita una regla");

        g.MapDelete("/{id:int}", async (int id, FinanzasDbContext db) =>
        {
            var rule = await db.CategoryRules.FirstOrDefaultAsync(r => r.Id == id);
            if (rule is null) return Results.NotFound();
            db.CategoryRules.Remove(rule);
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).WithSummary("Borra una regla");

        g.MapGet("/test", async (string? description, TransactionType? type, CategorizationService categorization) =>
        {
            var match = CategoryRuleMatcher.Match(description, type ?? TransactionType.Gasto, await categorization.GetRulesAsync());
            return new RuleTestResult(match?.Id, match?.CategoryId, match?.Category?.Name);
        }).WithSummary("Indica qué regla se aplicaría a una descripción");

        g.MapPost("/apply", async (CategorizationService categorization) =>
            new RuleApplyResult(await categorization.ApplyToUncategorizedAsync()))
            .WithSummary("Aplica las reglas a los movimientos que no tienen categoría");

        return api;
    }

    private static async Task<IResult?> Apply(CategoryRule rule, RuleInput input, FinanzasDbContext db)
    {
        var pattern = input.Pattern?.Trim() ?? "";
        if (pattern.Length is 0 or > 100) return Invalid("El patrón es obligatorio (máx. 100 caracteres).");
        if (TextNormalizer.Normalize(pattern).Length < 2) return Invalid("El patrón debe tener al menos 2 caracteres.");
        if (input.Priority is < 0 or > 10_000) return Invalid("La prioridad debe estar entre 0 y 10.000.");
        if (!await db.Categories.AnyAsync(c => c.Id == input.CategoryId)) return Invalid("La categoría no existe.");

        rule.Pattern = pattern; rule.MatchType = input.MatchType; rule.CategoryId = input.CategoryId;
        rule.Priority = input.Priority; rule.Enabled = input.Enabled;
        return null;
    }
}
