namespace Finanzas.Domain;

public record CategoryTotal(int? CategoryId, string Name, string Color, decimal Total);

public record MonthlySummary(int Year, int Month, decimal Income, decimal Expenses)
{
    public decimal Net => Income - Expenses;
    public decimal SavingsRate => Income == 0 ? 0 : Math.Round(Net / Income, 4);
}

public record NetWorthPoint(int Year, int Month, decimal Value);

public enum BudgetStatus { Ok, Aviso, Superado }

public record BudgetUsage(int BudgetId, int CategoryId, string CategoryName, decimal Limit, decimal Spent)
{
    public decimal Remaining => Limit - Spent;
    public decimal Ratio => Limit == 0 ? 0 : Math.Round(Spent / Limit, 4);
    public BudgetStatus Status => Ratio >= 1 ? BudgetStatus.Superado : Ratio >= 0.8m ? BudgetStatus.Aviso : BudgetStatus.Ok;
}

/// <summary>Cálculos financieros puros, sin dependencias de base de datos.</summary>
public static class FinanceCalculator
{
    /// <summary>Efecto de un movimiento sobre el saldo de una cuenta concreta.</summary>
    public static decimal EffectOn(Transaction t, int accountId) => t.Type switch
    {
        TransactionType.Ingreso when t.AccountId == accountId => t.Amount,
        TransactionType.Gasto when t.AccountId == accountId => -t.Amount,
        TransactionType.Transferencia when t.AccountId == accountId => -t.Amount,
        TransactionType.Transferencia when t.TargetAccountId == accountId => t.Amount,
        _ => 0m
    };

    public static decimal Balance(Account account, IEnumerable<Transaction> transactions, DateOnly? upTo = null) =>
        account.InitialBalance + transactions
            .Where(t => upTo is null || t.Date <= upTo)
            .Sum(t => EffectOn(t, account.Id));

    public static decimal NetWorth(IEnumerable<Account> accounts, IReadOnlyCollection<Transaction> transactions, DateOnly? upTo = null) =>
        accounts.Where(a => !a.Archived).Sum(a => Balance(a, transactions, upTo));

    /// <summary>Patrimonio al cierre de cada uno de los últimos <paramref name="months"/> meses.</summary>
    public static IReadOnlyList<NetWorthPoint> NetWorthHistory(
        IReadOnlyCollection<Account> accounts, IReadOnlyCollection<Transaction> transactions, DateOnly until, int months)
    {
        var first = new DateOnly(until.Year, until.Month, 1).AddMonths(-(months - 1));
        return Enumerable.Range(0, months).Select(i =>
        {
            var m = first.AddMonths(i);
            var end = new DateOnly(m.Year, m.Month, DateTime.DaysInMonth(m.Year, m.Month));
            return new NetWorthPoint(m.Year, m.Month, NetWorth(accounts, transactions, end));
        }).ToList();
    }

    /// <summary>Resumen de un mes. Las transferencias no cuentan como ingreso ni gasto.</summary>
    public static MonthlySummary Summarize(IEnumerable<Transaction> transactions, int year, int month)
    {
        var inMonth = transactions.Where(t => t.Date.Year == year && t.Date.Month == month).ToList();
        return new MonthlySummary(year, month,
            inMonth.Where(t => t.Type == TransactionType.Ingreso).Sum(t => t.Amount),
            inMonth.Where(t => t.Type == TransactionType.Gasto).Sum(t => t.Amount));
    }

    /// <summary>Últimos <paramref name="months"/> meses hasta <paramref name="until"/> incluido, del más antiguo al más reciente.</summary>
    public static IReadOnlyList<MonthlySummary> Trend(IReadOnlyCollection<Transaction> transactions, DateOnly until, int months)
    {
        var result = new List<MonthlySummary>();
        var start = new DateOnly(until.Year, until.Month, 1).AddMonths(-(months - 1));
        for (var i = 0; i < months; i++)
        {
            var d = start.AddMonths(i);
            result.Add(Summarize(transactions, d.Year, d.Month));
        }
        return result;
    }

    public static IReadOnlyList<CategoryTotal> ExpensesByCategory(
        IEnumerable<Transaction> transactions, IEnumerable<Category> categories, int year, int month)
    {
        var lookup = categories.ToDictionary(c => c.Id);
        return transactions
            .Where(t => t.Type == TransactionType.Gasto && t.Date.Year == year && t.Date.Month == month)
            .GroupBy(t => t.CategoryId)
            .Select(g =>
            {
                var cat = g.Key is int id && lookup.TryGetValue(id, out var c) ? c : null;
                return new CategoryTotal(g.Key, cat?.Name ?? "Sin categoría", cat?.Color ?? "#898781", g.Sum(t => t.Amount));
            })
            .OrderByDescending(x => x.Total)
            .ToList();
    }

    public static IReadOnlyList<BudgetUsage> BudgetUsages(
        IEnumerable<Budget> budgets, IEnumerable<Transaction> transactions, IEnumerable<Category> categories, int year, int month)
    {
        var lookup = categories.ToDictionary(c => c.Id);
        var spent = transactions
            .Where(t => t.Type == TransactionType.Gasto && t.CategoryId != null && t.Date.Year == year && t.Date.Month == month)
            .GroupBy(t => t.CategoryId!.Value)
            .ToDictionary(g => g.Key, g => g.Sum(t => t.Amount));

        return budgets
            .Where(b => b.Year == year && b.Month == month)
            .Select(b => new BudgetUsage(b.Id, b.CategoryId,
                lookup.TryGetValue(b.CategoryId, out var c) ? c.Name : "?",
                b.Limit, spent.GetValueOrDefault(b.CategoryId)))
            .OrderByDescending(u => u.Ratio)
            .ToList();
    }

    /// <summary>Cuánto hay que ahorrar al mes para llegar a la meta a tiempo.</summary>
    public static decimal? MonthlyContributionNeeded(SavingsGoal goal, DateOnly today)
    {
        if (goal.Completed) return 0;
        if (goal.Deadline is not DateOnly deadline) return null;
        var months = (deadline.Year - today.Year) * 12 + deadline.Month - today.Month;
        var remaining = goal.TargetAmount - goal.CurrentAmount;
        return months <= 0 ? remaining : Math.Round(remaining / months, 2);
    }
}
