using Finanzas.Domain;
using Microsoft.EntityFrameworkCore;

namespace Finanzas.Infrastructure.Services;

/// <summary>Aplica las reglas de categorización del usuario de la sesión.</summary>
public sealed class CategorizationService(FinanzasDbContext db)
{
    private List<CategoryRule>? _rules;

    /// <summary>
    /// Reglas del usuario con su categoría cargada. Se leen una sola vez por petición: este servicio es
    /// <c>Scoped</c>, y en una importación se consultan cientos de veces.
    /// </summary>
    public async Task<IReadOnlyList<CategoryRule>> GetRulesAsync(CancellationToken ct = default) =>
        _rules ??= await db.CategoryRules.AsNoTracking().Include(r => r.Category).ToListAsync(ct);

    /// <summary>Categoría sugerida para una descripción y un tipo, o null si ninguna regla coincide.</summary>
    public async Task<int?> SuggestAsync(string? description, TransactionType type, CancellationToken ct = default) =>
        CategoryRuleMatcher.Match(description, type, await GetRulesAsync(ct))?.CategoryId;

    /// <summary>
    /// Asigna categoría a todos los movimientos sin categoría que encajen en alguna regla.
    /// </summary>
    /// <returns>Número de movimientos categorizados.</returns>
    /// <remarks>Nunca cambia una categoría ya asignada: el usuario puede haberla corregido a mano.</remarks>
    public async Task<int> ApplyToUncategorizedAsync(CancellationToken ct = default)
    {
        var rules = await GetRulesAsync(ct);
        if (rules.Count == 0) return 0;

        var pending = await db.Transactions
            .Where(t => t.CategoryId == null && t.Type != TransactionType.Transferencia)
            .ToListAsync(ct);

        var changed = 0;
        foreach (var t in pending)
        {
            if (CategoryRuleMatcher.Match(t.Description, t.Type, rules) is { } rule)
            {
                t.CategoryId = rule.CategoryId;
                changed++;
            }
        }
        await db.SaveChangesAsync(ct);
        return changed;
    }
}
