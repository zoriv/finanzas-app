namespace Finanzas.Domain;

/// <summary>Gasto día a día, para los gráficos de "últimos 7 días" y de gasto acumulado del mes.</summary>
public static class DailySpending
{
    /// <summary>Máximo de días que se calculan de una vez (evita rangos absurdos desde la API).</summary>
    public const int MaxDays = 366;

    /// <summary>
    /// Un elemento por cada día entre <paramref name="from"/> y <paramref name="to"/> (ambos incluidos),
    /// también los días sin gasto, para que los gráficos no tengan huecos.
    /// </summary>
    /// <param name="transactions">Movimientos; solo cuentan los de tipo <see cref="TransactionType.Gasto"/>.</param>
    /// <param name="from">Primer día.</param>
    /// <param name="to">Último día. Si es anterior a <paramref name="from"/>, el resultado está vacío.</param>
    /// <exception cref="ArgumentOutOfRangeException">Si el rango supera <see cref="MaxDays"/> días.</exception>
    public static IReadOnlyList<DailyTotal> Between(IEnumerable<Transaction> transactions, DateOnly from, DateOnly to)
    {
        if (to < from) return [];
        var days = to.DayNumber - from.DayNumber + 1;
        if (days > MaxDays) throw new ArgumentOutOfRangeException(nameof(to), $"El rango no puede superar {MaxDays} días.");

        var byDay = transactions
            .Where(t => t.Type == TransactionType.Gasto && t.Date >= from && t.Date <= to)
            .GroupBy(t => t.Date)
            .ToDictionary(g => g.Key, g => g.Sum(t => t.Amount));

        var result = new List<DailyTotal>(days);
        var cumulative = 0m;
        for (var d = from; d <= to; d = d.AddDays(1))
        {
            var expenses = byDay.GetValueOrDefault(d);
            cumulative += expenses;
            result.Add(new DailyTotal(d, expenses, cumulative));
        }
        return result;
    }

    /// <summary>Los <paramref name="days"/> días que terminan en <paramref name="today"/> (incluido).</summary>
    public static IReadOnlyList<DailyTotal> LastDays(IEnumerable<Transaction> transactions, DateOnly today, int days = 7) =>
        Between(transactions, today.AddDays(1 - days), today);

    /// <summary>
    /// Fecha del último movimiento que afecta a la cuenta (como origen o destino), o null si no tiene ninguno.
    /// Se muestra como "último uso" en la lista de cuentas.
    /// </summary>
    public static DateOnly? LastUse(int accountId, IEnumerable<Transaction> transactions) =>
        transactions.Where(t => t.AccountId == accountId || t.TargetAccountId == accountId)
            .Select(t => (DateOnly?)t.Date).Max();
}
