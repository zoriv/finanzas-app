using Finanzas.Domain;
using Finanzas.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Finanzas.Api.Endpoints.EndpointHelpers;

namespace Finanzas.Api.Endpoints;

public static class DashboardEndpoints
{
    public static RouteGroupBuilder MapDashboard(this RouteGroupBuilder api)
    {
        api.MapGet("/dashboard", async (FinanzasDbContext db, int? year, int? month) =>
        {
            var (y, m) = YearMonth(year, month);
            var txs = await db.Transactions.AsNoTracking().ToListAsync();
            var accounts = await db.Accounts.AsNoTracking().OrderBy(a => a.Id).ToListAsync();
            var categories = await db.Categories.AsNoTracking().ToListAsync();
            var budgets = await db.Budgets.AsNoTracking().Where(b => b.Year == y && b.Month == m).ToListAsync();
            var endOfMonth = new DateOnly(y, m, DateTime.DaysInMonth(y, m));

            return new DashboardView(
                FinanceCalculator.NetWorth(accounts, txs),
                FinanceCalculator.Summarize(txs, y, m),
                FinanceCalculator.Trend(txs, endOfMonth, 6),
                FinanceCalculator.NetWorthHistory(accounts, txs, endOfMonth, 6),
                FinanceCalculator.ExpensesByCategory(txs, categories, y, m),
                FinanceCalculator.BudgetUsages(budgets, txs, categories, y, m),
                accounts.Where(a => !a.Archived).Select(a => a.ToView(txs)).ToList(),
                await TransactionEndpoints.Query(db, null, endOfMonth, null, null, null, 8));
        }).WithTags("Resumen");

        return api;
    }
}
