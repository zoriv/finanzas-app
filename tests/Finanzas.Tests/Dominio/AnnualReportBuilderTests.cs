using Finanzas.Domain;
using Finanzas.Domain.Reports;

namespace Finanzas.Tests;

/// <summary>Construcción del informe anual.</summary>
public class AnnualReportBuilderTests
{
    private static readonly Category Comida = new() { Id = 1, Name = "Comida", Kind = CategoryKind.Gasto, Color = "#111111" };
    private static readonly Category Casa = new() { Id = 2, Name = "Casa", Kind = CategoryKind.Gasto, Color = "#222222" };

    private static Transaction Tx(string date, TransactionType type, decimal amount, Category? cat = null, string desc = "") =>
        new() { Date = DateOnly.Parse(date), Type = type, Amount = amount, CategoryId = cat?.Id, Description = desc };

    private static readonly Transaction[] Data =
    [
        Tx("2025-06-01", TransactionType.Ingreso, 1000),
        Tx("2025-06-02", TransactionType.Gasto, 500, Comida),
        Tx("2026-01-01", TransactionType.Ingreso, 2000),
        Tx("2026-01-05", TransactionType.Gasto, 300, Comida, "Súper enero"),
        Tx("2026-01-06", TransactionType.Gasto, 800, Casa, "Alquiler"),
        Tx("2026-02-01", TransactionType.Ingreso, 2000),
        Tx("2026-02-03", TransactionType.Gasto, 100, Comida),
        Tx("2026-02-04", TransactionType.Gasto, 50),                       // sin categoría
        Tx("2026-03-01", TransactionType.Transferencia, 999),              // no cuenta como ingreso ni gasto
    ];

    [Fact]
    public void Totals_exclude_transfers_and_other_years()
    {
        var r = AnnualReportBuilder.Build(2026, Data, [Comida, Casa]);
        Assert.Equal(4000, r.TotalIncome);
        Assert.Equal(1250, r.TotalExpenses);
        Assert.Equal(2750, r.Net);
        Assert.Equal(12, r.Months.Count);
        Assert.Equal(0, r.Months[2].Income + r.Months[2].Expenses); // marzo: solo una transferencia
    }

    [Fact]
    public void Categories_are_sorted_by_total_with_a_monthly_breakdown()
    {
        var r = AnnualReportBuilder.Build(2026, Data, [Comida, Casa]);
        Assert.Equal(["Casa", "Comida", "Sin categoría"], r.Categories.Select(c => c.Name));
        var comida = r.Categories.Single(c => c.Name == "Comida");
        Assert.Equal(400, comida.Total);
        Assert.Equal(300, comida.Monthly[0]);
        Assert.Equal(100, comida.Monthly[1]);
        Assert.Equal(12, comida.Monthly.Count);
    }

    [Fact]
    public void Best_and_worst_months_and_average_use_only_active_months()
    {
        var r = AnnualReportBuilder.Build(2026, Data, [Comida, Casa]);
        Assert.Equal(2, r.BestMonth);  // febrero: ahorro 1.850
        Assert.Equal(1, r.WorstMonth); // enero: ahorro 900
        Assert.Equal(625, r.AverageMonthlyExpense); // (1.100 + 150) / 2 meses con actividad
    }

    [Fact]
    public void Top_expenses_and_previous_year_comparison()
    {
        var r = AnnualReportBuilder.Build(2026, Data, [Comida, Casa]);
        Assert.Equal("Alquiler", r.TopExpenses[0].Description);
        Assert.Equal("Casa", r.TopExpenses[0].CategoryName);
        Assert.NotNull(r.PreviousYear);
        Assert.Equal(3m, r.PreviousYear!.IncomeChange);  // 1.000 → 4.000 = +300 %
        Assert.Equal(1.5m, r.PreviousYear.ExpenseChange); // 500 → 1.250 = +150 %
    }

    [Fact]
    public void Empty_year_has_no_best_month_and_no_comparison()
    {
        var r = AnnualReportBuilder.Build(2030, Data, [Comida, Casa]);
        Assert.Null(r.BestMonth);
        Assert.Null(r.PreviousYear);
        Assert.Empty(r.Categories);
        Assert.Equal(0, r.SavingsRate);
    }
}
