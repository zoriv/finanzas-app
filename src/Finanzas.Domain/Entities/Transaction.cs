namespace Finanzas.Domain;

/// <summary>Movimiento de dinero: un ingreso, un gasto o una transferencia entre cuentas propias.</summary>
/// <remarks>
/// No implementa <see cref="IUserOwned"/>: pertenece al dueño de su cuenta de origen (<see cref="AccountId"/>),
/// y el filtro por usuario se aplica a través de esa relación. Validación: <see cref="TransactionValidator"/>.
/// </remarks>
public class Transaction
{
    public int Id { get; set; }

    /// <summary>Cuenta de la que sale (gasto, transferencia) o a la que entra (ingreso) el dinero.</summary>
    public int AccountId { get; set; }
    public Account? Account { get; set; }

    /// <summary>Solo para transferencias: cuenta que recibe el dinero. Debe ser distinta de <see cref="AccountId"/>.</summary>
    public int? TargetAccountId { get; set; }
    public Account? TargetAccount { get; set; }

    /// <summary>Categoría opcional. Las transferencias nunca llevan categoría.</summary>
    public int? CategoryId { get; set; }
    public Category? Category { get; set; }

    /// <summary>Fecha contable (sin hora).</summary>
    public DateOnly Date { get; set; }

    /// <summary>Importe siempre positivo, redondeado a 2 decimales; el signo lo da <see cref="Type"/>.</summary>
    public decimal Amount { get; set; }

    public TransactionType Type { get; set; }

    /// <summary>Texto libre. Máximo 200 caracteres. Las reglas de categorización se aplican sobre él.</summary>
    public string Description { get; set; } = "";

    /// <summary>Movimiento recurrente que lo generó, si lo hay. Sirve para trazabilidad y para no duplicar.</summary>
    public int? RecurringTransactionId { get; set; }

    /// <summary>Tickets y facturas adjuntos. Se borran (registro y archivo) al borrar el movimiento.</summary>
    public List<TransactionAttachment> Attachments { get; set; } = [];
}
