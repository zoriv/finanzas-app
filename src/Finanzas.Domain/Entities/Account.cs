namespace Finanzas.Domain;

/// <summary>
/// Cuenta donde se guarda dinero: bancaria, efectivo, tarjeta, inversión…
/// </summary>
/// <remarks>
/// El saldo no se almacena: se calcula como <see cref="InitialBalance"/> más el efecto de todos sus movimientos
/// (ver <see cref="FinanceCalculator.Balance"/>). Así nunca puede quedar desincronizado.
/// </remarks>
public class Account : IUserOwned
{
    public int Id { get; set; }

    /// <inheritdoc />
    public string UserId { get; set; } = "";

    /// <summary>Nombre visible, p. ej. "Cuenta nómina". Máximo 80 caracteres.</summary>
    public required string Name { get; set; }

    public AccountType Type { get; set; }

    /// <summary>Código ISO 4217 de la moneda (3 letras). Por defecto, euros.</summary>
    public string Currency { get; set; } = "EUR";

    /// <summary>Saldo que tenía la cuenta antes del primer movimiento registrado en la aplicación.</summary>
    public decimal InitialBalance { get; set; }

    /// <summary>Fecha de alta en la aplicación (UTC).</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Una cuenta archivada conserva sus movimientos pero no aparece en el resumen,
    /// no suma al patrimonio y no se ofrece al crear movimientos nuevos.
    /// </summary>
    public bool Archived { get; set; }
}
