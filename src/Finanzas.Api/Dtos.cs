using Finanzas.Domain;

namespace Finanzas.Api;

public record AccountInput(string Name, AccountType Type, string? Currency, decimal InitialBalance, bool Archived = false);
public record AccountView(int Id, string Name, AccountType Type, string Currency, decimal InitialBalance, decimal Balance, bool Archived);

public record CategoryInput(string Name, CategoryKind Kind, string? Color);

public record TransactionInput(
    int AccountId, TransactionType Type, decimal Amount, DateOnly Date,
    string? Description, int? CategoryId, int? TargetAccountId);

public record TransactionView(
    int Id, DateOnly Date, TransactionType Type, decimal Amount, string Description,
    int AccountId, string AccountName, int? TargetAccountId, string? TargetAccountName,
    int? CategoryId, string? CategoryName, string? CategoryColor);

public record BudgetInput(int CategoryId, int Year, int Month, decimal Limit);

public record GoalInput(string Name, decimal TargetAmount, decimal CurrentAmount, DateOnly? Deadline);
public record GoalView(int Id, string Name, decimal TargetAmount, decimal CurrentAmount, DateOnly? Deadline,
    decimal Progress, bool Completed, decimal? MonthlyNeeded);
public record ContributionInput(decimal Amount);

public record DashboardView(
    decimal NetWorth,
    MonthlySummary Month,
    IReadOnlyList<MonthlySummary> Trend,
    IReadOnlyList<NetWorthPoint> NetWorthHistory,
    IReadOnlyList<CategoryTotal> ExpensesByCategory,
    IReadOnlyList<BudgetUsage> Budgets,
    IReadOnlyList<AccountView> Accounts,
    IReadOnlyList<TransactionView> Recent);
