namespace Finanzas.Domain;

/// <summary>
/// Cómo compara una <see cref="CategoryRule"/> su patrón con la descripción del movimiento.
/// Todas las comparaciones ignoran mayúsculas, tildes y espacios repetidos.
/// </summary>
public enum RuleMatchType
{
    /// <summary>La descripción contiene el patrón en cualquier posición.</summary>
    Contiene,

    /// <summary>La descripción empieza por el patrón.</summary>
    EmpiezaPor,

    /// <summary>La descripción es exactamente el patrón.</summary>
    Exacto
}
