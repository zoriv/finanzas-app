namespace Finanzas.Api;

/// <summary>Datos para crear o actualizar el presupuesto de una categoría en un mes.</summary>
/// <remarks>Si ya existe un presupuesto para esa categoría y mes, se actualiza su límite (upsert).</remarks>
/// <param name="CategoryId">Categoría de gasto del usuario.</param>
/// <param name="Year">Año (2000-2100).</param>
/// <param name="Month">Mes (1-12).</param>
/// <param name="Limit">Límite positivo.</param>
public record BudgetInput(int CategoryId, int Year, int Month, decimal Limit);
