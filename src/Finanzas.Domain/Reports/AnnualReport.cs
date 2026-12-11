namespace Finanzas.Domain.Reports;

/// <summary>Resumen financiero de un año natural.</summary>
/// <param name="Year">Año del informe.</param>
/// <param name="Months">Exactamente 12 elementos, de enero a diciembre.</param>
/// <param name="TotalIncome">Suma de ingresos del año (sin transferencias).</param>
/// <param name="TotalExpenses">Suma de gastos del año (sin transferencias).</param>
/// <param name="AverageMonthlyExpense">Gasto medio de los meses con actividad, o 0 si no hubo ninguno.</param>
/// <param name="Categories">Gasto por categoría con su desglose mensual, de mayor a menor total.</param>
/// <param name="TopExpenses">Los 10 gastos individuales más altos del año.</param>
/// <param name="BestMonth">Mes (1-12) con mayor ahorro, o null si no hubo actividad.</param>
/// <param name="WorstMonth">Mes (1-12) con menor ahorro, o null si no hubo actividad.</param>
/// <param name="PreviousYear">Comparación con el año anterior, o null si aquel no tuvo actividad.</param>
public record AnnualReport(
    int Year,
    IReadOnlyList<MonthlySummary> Months,
    decimal TotalIncome,
    decimal TotalExpenses,
    decimal AverageMonthlyExpense,
    IReadOnlyList<CategoryYearTotal> Categories,
    IReadOnlyList<TopExpense> TopExpenses,
    int? BestMonth,
    int? WorstMonth,
    YearComparison? PreviousYear)
{
    /// <summary>Ahorro del año: ingresos menos gastos.</summary>
    public decimal Net => TotalIncome - TotalExpenses;

    /// <summary>Tasa de ahorro anual con 4 decimales (0 si no hubo ingresos).</summary>
    public decimal SavingsRate => TotalIncome == 0 ? 0 : Math.Round(Net / TotalIncome, 4);
}

/// <summary>Gasto anual de una categoría y su reparto por meses.</summary>
/// <param name="Monthly">12 importes, de enero a diciembre.</param>
public record CategoryYearTotal(int? CategoryId, string Name, string Color, decimal Total, IReadOnlyList<decimal> Monthly);

/// <summary>Un gasto individual destacado.</summary>
public record TopExpense(DateOnly Date, string Description, string? CategoryName, decimal Amount);

/// <summary>Variación respecto al año anterior.</summary>
/// <param name="IncomeChange">Variación relativa de ingresos (0,10 = +10 %), o null si el año anterior fue 0.</param>
/// <param name="ExpenseChange">Variación relativa de gastos, o null si el año anterior fue 0.</param>
public record YearComparison(decimal PreviousIncome, decimal PreviousExpenses, decimal? IncomeChange, decimal? ExpenseChange);
