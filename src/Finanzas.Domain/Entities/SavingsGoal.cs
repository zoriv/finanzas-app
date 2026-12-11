namespace Finanzas.Domain;

/// <summary>Objetivo de ahorro, p. ej. "Vacaciones: 1.800 € antes de junio".</summary>
/// <remarks>
/// El progreso es independiente de las cuentas: el usuario registra aportaciones y retiradas a mano.
/// Así una misma cuenta de ahorro puede financiar varias metas.
/// </remarks>
public class SavingsGoal : IUserOwned
{
    public int Id { get; set; }

    /// <inheritdoc />
    public string UserId { get; set; } = "";

    public required string Name { get; set; }

    /// <summary>Importe que se quiere alcanzar. Siempre mayor que cero.</summary>
    public decimal TargetAmount { get; set; }

    /// <summary>Importe ahorrado hasta ahora. Nunca es negativo.</summary>
    public decimal CurrentAmount { get; set; }

    /// <summary>Fecha límite opcional; con ella se calcula la aportación mensual necesaria.</summary>
    public DateOnly? Deadline { get; set; }

    /// <summary>Fracción completada, entre 0 y 1 (no pasa de 1 aunque se supere el objetivo). No se guarda.</summary>
    public decimal Progress => TargetAmount <= 0 ? 0 : Math.Min(1m, CurrentAmount / TargetAmount);

    /// <summary>Indica si ya se ha alcanzado el objetivo. No se guarda.</summary>
    public bool Completed => CurrentAmount >= TargetAmount;
}
