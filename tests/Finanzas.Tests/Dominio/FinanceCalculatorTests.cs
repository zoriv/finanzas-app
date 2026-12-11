using Finanzas.Domain;

namespace Finanzas.Tests;

public class FinanceCalculatorTests
{
    private static readonly Account Main = new() { Id = 1, Name = "Nómina", InitialBalance = 1000 };
    private static readonly Account Savings = new() { Id = 2, Name = "Ahorro", InitialBalance = 500 };
    private static readonly Category Food = new() { Id = 10, Name = "Comida", Kind = CategoryKind.Gasto };
    private static readonly Category Fun = new() { Id = 11, Name = "Ocio", Kind = CategoryKind.Gasto };
    private static readonly Category Salary = new() { Id = 20, Name = "Nómina", Kind = CategoryKind.Ingreso };

    private static Transaction Tx(TransactionType type, decimal amount, string date, int account = 1, int? category = null, int? target = null) =>
        new() { Type = type, Amount = amount, Date = DateOnly.Parse(date), AccountId = account, CategoryId = category, TargetAccountId = target };

    private static readonly List<Transaction> Sample =
    [
        Tx(TransactionType.Ingreso, 2000, "2026-11-01", category: 20),
        Tx(TransactionType.Gasto, 300, "2026-11-05", category: 10),
        Tx(TransactionType.Gasto, 100, "2026-11-12", category: 11),
        Tx(TransactionType.Transferencia, 400, "2026-11-15", target: 2),
        Tx(TransactionType.Gasto, 50, "2026-12-02", category: 10),
    ];

    [Fact]
    public void Balance_applies_income_expenses_and_transfers_per_account()
    {
        Assert.Equal(1000 + 2000 - 300 - 100 - 400 - 50, FinanceCalculator.Balance(Main, Sample));
        Assert.Equal(500 + 400, FinanceCalculator.Balance(Savings, Sample));
    }

    [Fact]
    public void Balance_respects_cutoff_date()
    {
        Assert.Equal(1000 + 2000 - 300, FinanceCalculator.Balance(Main, Sample, DateOnly.Parse("2026-11-10")));
    }

    [Fact]
    public void Transfers_do_not_change_net_worth()
    {
        var withoutTransfer = Sample.Where(t => t.Type != TransactionType.Transferencia).ToList();
        Assert.Equal(FinanceCalculator.NetWorth([Main, Savings], withoutTransfer),
                     FinanceCalculator.NetWorth([Main, Savings], Sample));
    }

    [Fact]
    public void Archived_accounts_are_excluded_from_net_worth()
    {
        var archived = new Account { Id = 3, Name = "Vieja", InitialBalance = 9999, Archived = true };
        Assert.Equal(FinanceCalculator.NetWorth([Main, Savings], Sample),
                     FinanceCalculator.NetWorth([Main, Savings, archived], Sample));
    }

    [Fact]
    public void Summarize_ignores_transfers_and_other_months()
    {
        var s = FinanceCalculator.Summarize(Sample, 2026, 11);
        Assert.Equal(2000, s.Income);
        Assert.Equal(400, s.Expenses);
        Assert.Equal(1600, s.Net);
        Assert.Equal(0.8m, s.SavingsRate);
    }

    [Fact]
    public void Savings_rate_is_zero_without_income()
    {
        Assert.Equal(0, FinanceCalculator.Summarize(Sample, 2026, 12).SavingsRate);
    }

    [Fact]
    public void Trend_returns_requested_months_oldest_first()
    {
        var trend = FinanceCalculator.Trend(Sample, DateOnly.Parse("2026-12-31"), 3);
        Assert.Equal([(2026, 10), (2026, 11), (2026, 12)], trend.Select(t => (t.Year, t.Month)));
        Assert.Equal(2000, trend[1].Income);
    }

    [Fact]
    public void Trend_crosses_year_boundary()
    {
        var trend = FinanceCalculator.Trend(Sample, DateOnly.Parse("2027-02-10"), 4);
        Assert.Equal([(2026, 11), (2026, 12), (2027, 1), (2027, 2)], trend.Select(t => (t.Year, t.Month)));
    }

    [Fact]
    public void Net_worth_history_tracks_month_end_balances()
    {
        var h = FinanceCalculator.NetWorthHistory([Main, Savings], Sample, DateOnly.Parse("2026-12-31"), 3);
        Assert.Equal([1500m, 1500m + 1600m, 1500m + 1600m - 50m], h.Select(p => p.Value));
    }

    [Fact]
    public void Expenses_by_category_sorted_descending_with_uncategorized()
    {
        var txs = Sample.Append(Tx(TransactionType.Gasto, 20, "2026-11-20")).ToList();
        var r = FinanceCalculator.ExpensesByCategory(txs, [Food, Fun, Salary], 2026, 11);
        Assert.Equal(["Comida", "Ocio", "Sin categoría"], r.Select(x => x.Name));
        Assert.Equal([300m, 100m, 20m], r.Select(x => x.Total));
    }

    [Theory]
    [InlineData(500, BudgetStatus.Ok)]
    [InlineData(350, BudgetStatus.Aviso)]
    [InlineData(300, BudgetStatus.Superado)]
    [InlineData(200, BudgetStatus.Superado)]
    public void Budget_status_thresholds(decimal limit, BudgetStatus expected)
    {
        var budget = new Budget { Id = 1, CategoryId = 10, Year = 2026, Month = 11, Limit = limit };
        var usage = Assert.Single(FinanceCalculator.BudgetUsages([budget], Sample, [Food], 2026, 11));
        Assert.Equal(300, usage.Spent);
        Assert.Equal(expected, usage.Status);
        Assert.Equal(limit - 300, usage.Remaining);
    }

    [Fact]
    public void Budgets_from_other_months_are_ignored()
    {
        var budget = new Budget { Id = 1, CategoryId = 10, Year = 2026, Month = 10, Limit = 100 };
        Assert.Empty(FinanceCalculator.BudgetUsages([budget], Sample, [Food], 2026, 11));
    }

    [Fact]
    public void Monthly_contribution_spreads_remaining_amount()
    {
        var goal = new SavingsGoal { Name = "Viaje", TargetAmount = 1200, CurrentAmount = 200, Deadline = DateOnly.Parse("2027-04-30") };
        Assert.Equal(250m, FinanceCalculator.MonthlyContributionNeeded(goal, DateOnly.Parse("2026-12-11")));
    }

    [Fact]
    public void Monthly_contribution_edge_cases()
    {
        var today = DateOnly.Parse("2026-12-11");
        Assert.Null(FinanceCalculator.MonthlyContributionNeeded(new SavingsGoal { Name = "x", TargetAmount = 100 }, today));
        Assert.Equal(0, FinanceCalculator.MonthlyContributionNeeded(new SavingsGoal { Name = "x", TargetAmount = 100, CurrentAmount = 150 }, today));
        var overdue = new SavingsGoal { Name = "x", TargetAmount = 100, CurrentAmount = 40, Deadline = DateOnly.Parse("2026-11-01") };
        Assert.Equal(60, FinanceCalculator.MonthlyContributionNeeded(overdue, today));
    }

    [Fact]
    public void Goal_progress_is_capped_at_one()
    {
        Assert.Equal(1m, new SavingsGoal { Name = "x", TargetAmount = 100, CurrentAmount = 250 }.Progress);
        Assert.Equal(0.25m, new SavingsGoal { Name = "x", TargetAmount = 100, CurrentAmount = 25 }.Progress);
    }
}
