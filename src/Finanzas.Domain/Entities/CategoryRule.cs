namespace Finanzas.Domain;

/// <summary>
/// Regla de categorización automática: "si la descripción contiene <c>gasolina</c>, la categoría es Transporte".
/// </summary>
/// <remarks>
/// Se aplica al crear movimientos sin categoría, al importar extractos y bajo demanda sobre los movimientos
/// existentes sin categoría. Si varias reglas coinciden, gana la de menor <see cref="Priority"/>.
/// La lógica de comparación está en <see cref="CategoryRuleMatcher"/>.
/// </remarks>
public class CategoryRule : IUserOwned
{
    public int Id { get; set; }

    /// <inheritdoc />
    public string UserId { get; set; } = "";

    /// <summary>Texto a buscar en la descripción. Máximo 100 caracteres.</summary>
    public required string Pattern { get; set; }

    public RuleMatchType MatchType { get; set; } = RuleMatchType.Contiene;

    /// <summary>Categoría que se asigna cuando la regla coincide.</summary>
    public int CategoryId { get; set; }
    public Category? Category { get; set; }

    /// <summary>Orden de evaluación: un número menor se evalúa antes.</summary>
    public int Priority { get; set; } = 100;

    /// <summary>Las reglas desactivadas se conservan pero no se aplican.</summary>
    public bool Enabled { get; set; } = true;
}
