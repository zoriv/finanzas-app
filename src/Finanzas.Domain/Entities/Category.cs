namespace Finanzas.Domain;

/// <summary>Categoría para clasificar ingresos o gastos (p. ej. "Supermercado").</summary>
/// <remarks>El par (nombre, tipo) es único por usuario.</remarks>
public class Category : IUserOwned
{
    public int Id { get; set; }

    /// <inheritdoc />
    public string UserId { get; set; } = "";

    /// <summary>Nombre visible. Máximo 60 caracteres.</summary>
    public required string Name { get; set; }

    public CategoryKind Kind { get; set; }

    /// <summary>Color en formato <c>#RRGGBB</c>, usado en gráficos y etiquetas.</summary>
    public string Color { get; set; } = "#2f5fe3";
}
