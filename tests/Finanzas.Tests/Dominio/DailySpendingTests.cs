using Finanzas.Domain;

namespace Finanzas.Tests;

/// <summary>Gasto diario, acumulado y último uso de una cuenta.</summary>
public class DailySpendingTests
{
    private static Transaction Tx(string date, TransactionType type, decimal amount, int account = 1, int? target = null) =>
        new() { Date = DateOnly.Parse(date), Type = type, Amount = amount, AccountId = account, TargetAccountId = target };

    private static readonly Transaction[] Data =
    [
        Tx("2026-12-01", TransactionType.Gasto, 10),
        Tx("2026-12-01", TransactionType.Gasto, 5),
        Tx("2026-12-03", TransactionType.Gasto, 20),
        Tx("2026-12-03", TransactionType.Ingreso, 1000),        // los ingresos no cuentan
        Tx("2026-12-04", TransactionType.Transferencia, 300, 1, 2), // ni las transferencias
    ];

    [Fact]
    public void Includes_every_day_and_accumulates_only_expenses()
    {
        var days = DailySpending.Between(Data, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 4));
        Assert.Equal([15m, 0m, 20m, 0m], days.Select(d => d.Expenses));
        Assert.Equal([15m, 15m, 35m, 35m], days.Select(d => d.Cumulative));
    }

    [Fact]
    public void LastDays_returns_seven_days_ending_today()
    {
        var days = DailySpending.LastDays(Data, new DateOnly(2026, 12, 7));
        Assert.Equal(7, days.Count);
        Assert.Equal(new DateOnly(2026, 12, 1), days[0].Date);
        Assert.Equal(35m, days[^1].Cumulative);
    }

    [Fact]
    public void Inverted_range_is_empty_and_huge_range_is_rejected()
    {
        Assert.Empty(DailySpending.Between(Data, new DateOnly(2026, 12, 5), new DateOnly(2026, 12, 1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => DailySpending.Between(Data, new DateOnly(2020, 1, 1), new DateOnly(2026, 1, 1)));
    }

    [Fact]
    public void LastUse_counts_the_account_as_origin_or_destination()
    {
        Assert.Equal(new DateOnly(2026, 12, 4), DailySpending.LastUse(1, Data));
        Assert.Equal(new DateOnly(2026, 12, 4), DailySpending.LastUse(2, Data)); // destino de la transferencia
        Assert.Null(DailySpending.LastUse(99, Data));
    }
}
