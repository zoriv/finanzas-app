using Finanzas.Domain;

namespace Finanzas.Api;

/// <summary>Datos para crear o editar una regla de categorización.</summary>
/// <param name="Pattern">Texto a buscar (máx. 100). Se ignoran mayúsculas y tildes.</param>
/// <param name="Priority">Menor número = se evalúa antes. Por defecto 100.</param>
public record RuleInput(string Pattern, RuleMatchType MatchType, int CategoryId, int Priority = 100, bool Enabled = true);

/// <summary>Regla con el nombre y el tipo de su categoría.</summary>
public record RuleView(int Id, string Pattern, RuleMatchType MatchType, int CategoryId, string CategoryName,
    CategoryKind CategoryKind, string CategoryColor, int Priority, bool Enabled);

/// <summary>Resultado de probar una descripción contra las reglas.</summary>
/// <param name="RuleId">Regla que coincide, o null si no coincide ninguna.</param>
public record RuleTestResult(int? RuleId, int? CategoryId, string? CategoryName);

/// <summary>Resultado de aplicar las reglas a los movimientos sin categoría.</summary>
public record RuleApplyResult(int Categorized);
