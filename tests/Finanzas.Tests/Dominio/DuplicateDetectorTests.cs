using Finanzas.Domain;
using Finanzas.Domain.Import;

namespace Finanzas.Tests;

/// <summary>Detección de movimientos ya importados.</summary>
public class DuplicateDetectorTests
{
    private static readonly DateOnly Day = new(2026, 12, 2);

    [Fact]
    public void Matches_existing_transactions_ignoring_case_accents_and_spaces()
    {
        var existing = new[] { new Transaction { Date = Day, Type = TransactionType.Gasto, Amount = 54.30m, Description = "Compra Mercadona  Valéncia" } };
        var detector = new DuplicateDetector(existing);
        Assert.True(detector.IsDuplicate(Day, TransactionType.Gasto, 54.3m, "COMPRA MERCADONA VALENCIA"));
    }

    [Fact]
    public void Different_date_amount_or_type_is_not_a_duplicate()
    {
        var detector = new DuplicateDetector([new Transaction { Date = Day, Type = TransactionType.Gasto, Amount = 10, Description = "x" }]);
        Assert.False(detector.IsDuplicate(Day.AddDays(1), TransactionType.Gasto, 10, "x"));
        Assert.False(detector.IsDuplicate(Day, TransactionType.Gasto, 10.01m, "x"));
        Assert.False(detector.IsDuplicate(Day, TransactionType.Ingreso, 10, "x"));
    }

    [Fact]
    public void Identical_rows_within_the_same_file_are_detected_after_the_first()
    {
        var detector = new DuplicateDetector([]);
        Assert.False(detector.IsDuplicateAndRemember(Day, TransactionType.Gasto, 5, "Café"));
        Assert.True(detector.IsDuplicateAndRemember(Day, TransactionType.Gasto, 5, "cafe"));
    }
}
