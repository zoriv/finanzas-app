using Finanzas.Domain;
using Finanzas.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Finanzas.Api.Endpoints.EndpointHelpers;

namespace Finanzas.Api.Endpoints;

/// <summary>Pantalla de resumen: <c>GET /api/dashboard</c>.</summary>
public static class DashboardEndpoints
{
    /// <summary>Días hacia delante que se miran para los próximos movimientos recurrentes.</summary>
    private const int UpcomingDays = 30;

    public static RouteGroupBuilder MapDashboard(this RouteGroupBuilder api)
    {
        api.MapGet("/dashboard", async (FinanzasDbContext db, int? year, int? month) =>
        {
            var (y, m) = YearMonth(year, month);

            // Se cargan todos los movimientos del usuario una vez y se calcula en memoria. Para un uso personal
            // (miles de movimientos) es lo más simple y rápido. Ver ROADMAP 4.3 si hubiera que escalar.
            var txs = await db.Transactions.AsNoTracking().ToListAsync();
            var accounts = await db.Accounts.AsNoTracking().OrderBy(a => a.Id).ToListAsync();
            var categories = await db.Categories.AsNoTracking().ToListAsync();
            var budgets = await db.Budgets.AsNoTracking().Where(b => b.Year == y && b.Month == m).ToListAsync();
            var recurring = await db.RecurringTransactions.AsNoTracking().Where(r => r.Active).ToListAsync();
            var endOfMonth = new DateOnly(y, m, DateTime.DaysInMonth(y, m));

            return new DashboardView(
                FinanceCalculator.NetWorth(accounts, txs),
                FinanceCalculator.Summarize(txs, y, m),
                FinanceCalculator.Trend(txs, endOfMonth, 6),
                FinanceCalculator.NetWorthHistory(accounts, txs, endOfMonth, 6),
                FinanceCalculator.ExpensesByCategory(txs, categories, y, m),
                FinanceCalculator.BudgetUsages(budgets, txs, categories, y, m),
                accounts.Where(a => !a.Archived).Select(a => a.ToView(txs)).ToList(),
                await TransactionEndpoints.Query(db, null, endOfMonth, null, null, null, 8),
                Upcoming(recurring),
                DailySpending.LastDays(txs, Today));
        }).WithTags("Resumen").WithSummary("Datos del panel de resumen de un mes");

        api.MapGet("/spending/monthly", async (FinanzasDbContext db, int? year, int? month) =>
        {
            var (y, m) = YearMonth(year, month);
            var first = new DateOnly(y, m, 1);
            var last = first.AddMonths(1).AddDays(-1);
            // En el mes en curso solo hasta hoy: los días futuros saldrían a 0 y confundirían el acumulado.
            var until = Today >= first && Today < last ? Today : last;

            var txs = await db.Transactions.AsNoTracking().Where(t => t.Date >= first && t.Date <= last).ToListAsync();
            var budget = await db.Budgets.AsNoTracking().Where(b => b.Year == y && b.Month == m).SumAsync(b => (decimal?)b.Limit) ?? 0;
            var days = until < first ? [] : DailySpending.Between(txs, first, until);
            var total = days.Count > 0 ? days[^1].Cumulative : 0;
            var projected = days.Count == 0 || until == last ? total : Math.Round(total / days.Count * last.Day, 2);

            return new MonthlySpendingView(y, m, days, budget, total, projected);
        }).WithTags("Resumen").WithSummary("Gasto diario y acumulado del mes frente al presupuesto total");

        return api;
    }

    /// <summary>Próximos movimientos de todas las series activas en los siguientes <see cref="UpcomingDays"/> días.</summary>
    private static List<UpcomingRecurring> Upcoming(IEnumerable<RecurringTransaction> series)
    {
        var until = Today.AddDays(UpcomingDays);
        return series
            .SelectMany(r => RecurrenceSchedule.Upcoming(r, 6)
                .Where(d => d <= until)
                .Select(d => new UpcomingRecurring(r.Id, d, r.Description, r.Type, r.Amount)))
            .OrderBy(u => u.Date).ThenBy(u => u.Description)
            .Take(10)
            .ToList();
    }
}
