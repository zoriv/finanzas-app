namespace Finanzas.Domain.Reports;

/// <summary>Construye el <see cref="AnnualReport"/> a partir de los movimientos del usuario.</summary>
public static class AnnualReportBuilder
{
    /// <summary>Número de gastos individuales que se destacan en el informe.</summary>
    public const int TopExpenseCount = 10;

    /// <summary>Genera el informe del año indicado.</summary>
    /// <param name="year">Año natural.</param>
    /// <param name="transactions">
    /// Movimientos del usuario. Pueden incluir otros años: se filtran aquí, y los del año anterior
    /// se usan para la comparación.
    /// </param>
    /// <param name="categories">Categorías del usuario, para nombres y colores.</param>
    public static AnnualReport Build(int year, IReadOnlyCollection<Transaction> transactions, IReadOnlyCollection<Category> categories)
    {
        var lookup = categories.ToDictionary(c => c.Id);
        var inYear = transactions.Where(t => t.Date.Year == year).ToList();
        var expenses = inYear.Where(t => t.Type == TransactionType.Gasto).ToList();

        var months = Enumerable.Range(1, 12).Select(m => FinanceCalculator.Summarize(inYear, year, m)).ToList();
        var active = months.Where(m => m.Income != 0 || m.Expenses != 0).ToList();

        var categoryTotals = expenses
            .GroupBy(t => t.CategoryId)
            .Select(g =>
            {
                var cat = g.Key is int id && lookup.TryGetValue(id, out var c) ? c : null;
                var monthly = Enumerable.Range(1, 12).Select(m => g.Where(t => t.Date.Month == m).Sum(t => t.Amount)).ToList();
                return new CategoryYearTotal(g.Key, cat?.Name ?? "Sin categoría", cat?.Color ?? "#94a3b8", g.Sum(t => t.Amount), monthly);
            })
            .OrderByDescending(c => c.Total)
            .ToList();

        var top = expenses
            .OrderByDescending(t => t.Amount).ThenBy(t => t.Date)
            .Take(TopExpenseCount)
            .Select(t => new TopExpense(t.Date, t.Description,
                t.CategoryId is int id && lookup.TryGetValue(id, out var c) ? c.Name : null, t.Amount))
            .ToList();

        var totalIncome = months.Sum(m => m.Income);
        var totalExpenses = months.Sum(m => m.Expenses);

        return new AnnualReport(
            year, months, totalIncome, totalExpenses,
            active.Count == 0 ? 0 : Math.Round(active.Average(m => m.Expenses), 2),
            categoryTotals, top,
            active.Count == 0 ? null : active.MaxBy(m => m.Net)!.Month,
            active.Count == 0 ? null : active.MinBy(m => m.Net)!.Month,
            Compare(transactions, year - 1, totalIncome, totalExpenses));
    }

    /// <summary>Compara con el año anterior; null si ese año no tuvo ingresos ni gastos.</summary>
    private static YearComparison? Compare(IEnumerable<Transaction> transactions, int previousYear, decimal income, decimal expenses)
    {
        var prev = transactions.Where(t => t.Date.Year == previousYear).ToList();
        var prevIncome = prev.Where(t => t.Type == TransactionType.Ingreso).Sum(t => t.Amount);
        var prevExpenses = prev.Where(t => t.Type == TransactionType.Gasto).Sum(t => t.Amount);
        if (prevIncome == 0 && prevExpenses == 0) return null;

        static decimal? Change(decimal current, decimal previous) =>
            previous == 0 ? null : Math.Round((current - previous) / previous, 4);

        return new YearComparison(prevIncome, prevExpenses, Change(income, prevIncome), Change(expenses, prevExpenses));
    }
}
