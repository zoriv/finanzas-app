using Finanzas.Domain;

namespace Finanzas.Api;

/// <summary>Todo lo que necesita la pantalla de resumen, en una sola respuesta.</summary>
/// <param name="NetWorth">Patrimonio neto actual (cuentas no archivadas).</param>
/// <param name="Month">Ingresos y gastos del mes consultado.</param>
/// <param name="Trend">Ingresos y gastos de los 6 meses que terminan en el consultado.</param>
/// <param name="NetWorthHistory">Patrimonio al cierre de esos 6 meses.</param>
/// <param name="ExpensesByCategory">Gasto del mes por categoría, de mayor a menor.</param>
/// <param name="Budgets">Uso de los presupuestos del mes, del más gastado al menos.</param>
/// <param name="Accounts">Cuentas activas con su saldo.</param>
/// <param name="Recent">Últimos 8 movimientos hasta el final del mes consultado.</param>
/// <param name="Upcoming">Próximos movimientos recurrentes (30 días).</param>
/// <param name="LastSevenDays">Gasto de cada uno de los últimos 7 días, hasta hoy.</param>
public record DashboardView(
    decimal NetWorth,
    MonthlySummary Month,
    IReadOnlyList<MonthlySummary> Trend,
    IReadOnlyList<NetWorthPoint> NetWorthHistory,
    IReadOnlyList<CategoryTotal> ExpensesByCategory,
    IReadOnlyList<BudgetUsage> Budgets,
    IReadOnlyList<AccountView> Accounts,
    IReadOnlyList<TransactionView> Recent,
    IReadOnlyList<UpcomingRecurring> Upcoming,
    IReadOnlyList<DailyTotal> LastSevenDays);

/// <summary>Gasto diario y acumulado de un mes frente a lo presupuestado.</summary>
/// <param name="Days">Un elemento por día del mes (hasta hoy si es el mes en curso).</param>
/// <param name="TotalBudget">Suma de los presupuestos del mes, o 0 si no hay ninguno.</param>
/// <param name="TotalExpenses">Gasto total del mes hasta la fecha.</param>
/// <param name="ProjectedExpenses">
/// Estimación del gasto a fin de mes al ritmo actual (gasto medio diario × días del mes). Igual al total si el mes ya terminó.
/// </param>
public record MonthlySpendingView(int Year, int Month, IReadOnlyList<DailyTotal> Days, decimal TotalBudget,
    decimal TotalExpenses, decimal ProjectedExpenses);
