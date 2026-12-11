namespace Finanzas.Domain;

public enum AccountType { Corriente, Ahorro, Efectivo, TarjetaCredito, Inversion }

public enum CategoryKind { Ingreso, Gasto }

public enum TransactionType { Ingreso, Gasto, Transferencia }

/// <summary>Entidad que pertenece a un usuario. La infraestructura rellena y filtra <see cref="UserId"/>.</summary>
public interface IUserOwned
{
    string UserId { get; set; }
}

public class Account : IUserOwned
{
    public string UserId { get; set; } = "";
    public int Id { get; set; }
    public required string Name { get; set; }
    public AccountType Type { get; set; }
    public string Currency { get; set; } = "EUR";
    public decimal InitialBalance { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool Archived { get; set; }
}

public class Category : IUserOwned
{
    public string UserId { get; set; } = "";
    public int Id { get; set; }
    public required string Name { get; set; }
    public CategoryKind Kind { get; set; }
    public string Color { get; set; } = "#2a78d6";
}

public class Transaction
{
    public int Id { get; set; }
    public int AccountId { get; set; }
    public Account? Account { get; set; }

    /// <summary>Solo para transferencias: cuenta de destino.</summary>
    public int? TargetAccountId { get; set; }
    public Account? TargetAccount { get; set; }

    public int? CategoryId { get; set; }
    public Category? Category { get; set; }

    public DateOnly Date { get; set; }
    /// <summary>Importe siempre positivo; el signo lo da <see cref="Type"/>.</summary>
    public decimal Amount { get; set; }
    public TransactionType Type { get; set; }
    public string Description { get; set; } = "";
}

public class Budget : IUserOwned
{
    public string UserId { get; set; } = "";
    public int Id { get; set; }
    public int CategoryId { get; set; }
    public Category? Category { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public decimal Limit { get; set; }
}

public class SavingsGoal : IUserOwned
{
    public string UserId { get; set; } = "";
    public int Id { get; set; }
    public required string Name { get; set; }
    public decimal TargetAmount { get; set; }
    public decimal CurrentAmount { get; set; }
    public DateOnly? Deadline { get; set; }

    public decimal Progress => TargetAmount <= 0 ? 0 : Math.Min(1m, CurrentAmount / TargetAmount);
    public bool Completed => CurrentAmount >= TargetAmount;
}
