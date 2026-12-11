using Finanzas.Domain;

namespace Finanzas.Tests;

public class TransactionValidatorTests
{
    private static readonly Category Food = new() { Id = 1, Name = "Comida", Kind = CategoryKind.Gasto };
    private static readonly Category Salary = new() { Id = 2, Name = "Nómina", Kind = CategoryKind.Ingreso };

    [Fact]
    public void Valid_expense_passes()
    {
        var t = new Transaction { AccountId = 1, Type = TransactionType.Gasto, Amount = 10, CategoryId = 1 };
        Assert.Empty(TransactionValidator.Validate(t, Food));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Amount_must_be_positive(decimal amount)
    {
        var t = new Transaction { AccountId = 1, Type = TransactionType.Gasto, Amount = amount };
        Assert.Contains(TransactionValidator.Validate(t, null), e => e.Contains("importe"));
    }

    [Fact]
    public void Category_kind_must_match_type()
    {
        var t = new Transaction { AccountId = 1, Type = TransactionType.Ingreso, Amount = 10, CategoryId = 1 };
        Assert.Single(TransactionValidator.Validate(t, Food));
        Assert.Empty(TransactionValidator.Validate(t, Salary));
    }

    [Fact]
    public void Transfer_requires_distinct_target_and_no_category()
    {
        var noTarget = new Transaction { AccountId = 1, Type = TransactionType.Transferencia, Amount = 10 };
        var sameTarget = new Transaction { AccountId = 1, TargetAccountId = 1, Type = TransactionType.Transferencia, Amount = 10 };
        var withCategory = new Transaction { AccountId = 1, TargetAccountId = 2, CategoryId = 1, Type = TransactionType.Transferencia, Amount = 10 };
        var ok = new Transaction { AccountId = 1, TargetAccountId = 2, Type = TransactionType.Transferencia, Amount = 10 };

        Assert.NotEmpty(TransactionValidator.Validate(noTarget, null));
        Assert.NotEmpty(TransactionValidator.Validate(sameTarget, null));
        Assert.NotEmpty(TransactionValidator.Validate(withCategory, Food));
        Assert.Empty(TransactionValidator.Validate(ok, null));
    }

    [Fact]
    public void Non_transfer_cannot_have_target()
    {
        var t = new Transaction { AccountId = 1, TargetAccountId = 2, Type = TransactionType.Gasto, Amount = 10 };
        Assert.NotEmpty(TransactionValidator.Validate(t, null));
    }
}
