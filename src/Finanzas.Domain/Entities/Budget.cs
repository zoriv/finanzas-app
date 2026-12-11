namespace Finanzas.Domain;

/// <summary>Límite de gasto de una categoría para un mes concreto.</summary>
/// <remarks>
/// Solo hay un presupuesto por (categoría, año, mes). El grado de uso se calcula al consultarlo
/// con <see cref="FinanceCalculator.BudgetUsages"/>; no se guarda.
/// </remarks>
public class Budget : IUserOwned
{
    public int Id { get; set; }

    /// <inheritdoc />
    public string UserId { get; set; } = "";

    /// <summary>Categoría de gasto a la que se aplica el límite.</summary>
    public int CategoryId { get; set; }
    public Category? Category { get; set; }

    public int Year { get; set; }

    /// <summary>Mes, de 1 (enero) a 12 (diciembre).</summary>
    public int Month { get; set; }

    /// <summary>Importe máximo previsto para el mes. Siempre mayor que cero.</summary>
    public decimal Limit { get; set; }
}
