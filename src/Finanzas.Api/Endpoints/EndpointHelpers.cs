using Finanzas.Domain;

namespace Finanzas.Api.Endpoints;

internal static class EndpointHelpers
{
    public static IResult Invalid(params string[] errors) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { ["errores"] = errors });

    public static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);

    public static (int Year, int Month) YearMonth(int? year, int? month)
    {
        var today = DateTime.Today;
        var y = year is >= 2000 and <= 2100 ? year.Value : today.Year;
        return (y, month is >= 1 and <= 12 ? month.Value : today.Month);
    }

    public static AccountView ToView(this Account a, IReadOnlyCollection<Transaction> txs) =>
        new(a.Id, a.Name, a.Type, a.Currency, a.InitialBalance, FinanceCalculator.Balance(a, txs), a.Archived);

    public static GoalView ToView(this SavingsGoal g, DateOnly today) =>
        new(g.Id, g.Name, g.TargetAmount, g.CurrentAmount, g.Deadline, g.Progress, g.Completed,
            FinanceCalculator.MonthlyContributionNeeded(g, today));
}
