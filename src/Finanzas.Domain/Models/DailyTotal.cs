namespace Finanzas.Domain;

/// <summary>Gasto de un día y gasto acumulado desde el primer día del periodo.</summary>
/// <param name="Date">Día.</param>
/// <param name="Expenses">Suma de gastos de ese día (positiva; sin transferencias).</param>
/// <param name="Cumulative">Gasto acumulado desde el inicio del periodo hasta este día, incluido.</param>
public record DailyTotal(DateOnly Date, decimal Expenses, decimal Cumulative);
