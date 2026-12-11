namespace Finanzas.Domain;

/// <summary>Total gastado en una categoría durante un periodo.</summary>
/// <param name="CategoryId">Null para los movimientos sin categoría.</param>
/// <param name="Name">Nombre de la categoría, o "Sin categoría".</param>
/// <param name="Color">Color <c>#RRGGBB</c> para los gráficos.</param>
/// <param name="Total">Suma de importes (positiva).</param>
public record CategoryTotal(int? CategoryId, string Name, string Color, decimal Total);
