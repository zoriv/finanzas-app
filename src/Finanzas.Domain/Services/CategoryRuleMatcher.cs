namespace Finanzas.Domain;

/// <summary>Elige la categoría de un movimiento a partir de las reglas del usuario.</summary>
public static class CategoryRuleMatcher
{
    /// <summary>
    /// Devuelve la primera regla que coincide con la descripción, o null si ninguna coincide.
    /// </summary>
    /// <param name="description">Descripción del movimiento.</param>
    /// <param name="type">
    /// Tipo del movimiento. Solo se consideran reglas cuya categoría es del mismo tipo (ingreso o gasto).
    /// Las transferencias nunca se categorizan.
    /// </param>
    /// <param name="rules">Reglas del usuario, con <see cref="CategoryRule.Category"/> cargada.</param>
    /// <remarks>
    /// Orden de evaluación: <see cref="CategoryRule.Priority"/> ascendente y, a igual prioridad, el patrón más
    /// largo primero (más específico). Así "mercadona online" gana a "mercadona" si ambas tienen la misma prioridad.
    /// </remarks>
    public static CategoryRule? Match(string? description, TransactionType type, IEnumerable<CategoryRule> rules)
    {
        if (type == TransactionType.Transferencia) return null;
        var text = TextNormalizer.Normalize(description);
        if (text.Length == 0) return null;

        var kind = type == TransactionType.Ingreso ? CategoryKind.Ingreso : CategoryKind.Gasto;
        return rules
            .Where(r => r.Enabled && r.Category?.Kind == kind)
            .OrderBy(r => r.Priority)
            .ThenByDescending(r => r.Pattern.Length)
            .ThenBy(r => r.Id)
            .FirstOrDefault(r => Matches(text, r));
    }

    /// <summary>Indica si una descripción (ya normalizada) cumple el patrón de la regla.</summary>
    public static bool Matches(string normalizedDescription, CategoryRule rule)
    {
        var pattern = TextNormalizer.Normalize(rule.Pattern);
        if (pattern.Length == 0) return false;
        return rule.MatchType switch
        {
            RuleMatchType.Contiene => normalizedDescription.Contains(pattern, StringComparison.Ordinal),
            RuleMatchType.EmpiezaPor => normalizedDescription.StartsWith(pattern, StringComparison.Ordinal),
            RuleMatchType.Exacto => normalizedDescription == pattern,
            _ => false
        };
    }
}
