namespace Finanzas.Domain;

/// <summary>
/// Plantilla de un movimiento que se repite (nómina, alquiler, suscripciones…).
/// </summary>
/// <remarks>
/// <para>
/// Cuando <see cref="NextDate"/> llega o se supera, se crea un <see cref="Transaction"/> real por cada fecha
/// pendiente y <see cref="NextDate"/> avanza según <see cref="Frequency"/>
/// (ver <see cref="RecurrenceSchedule"/>). Lo hace una tarea en segundo plano y también puede pedirse a mano.
/// </para>
/// <para>
/// <see cref="NextDate"/> actúa como token de concurrencia: si dos instancias de la aplicación intentan generar
/// a la vez, solo una lo consigue y la otra descarta su trabajo. Así no se duplican movimientos.
/// </para>
/// </remarks>
public class RecurringTransaction : IUserOwned
{
    public int Id { get; set; }

    /// <inheritdoc />
    public string UserId { get; set; } = "";

    /// <summary>Cuenta de origen de los movimientos generados.</summary>
    public int AccountId { get; set; }
    public Account? Account { get; set; }

    /// <summary>Cuenta de destino, solo si <see cref="Type"/> es <see cref="TransactionType.Transferencia"/>.</summary>
    public int? TargetAccountId { get; set; }
    public Account? TargetAccount { get; set; }

    public int? CategoryId { get; set; }
    public Category? Category { get; set; }

    public TransactionType Type { get; set; }

    /// <summary>Importe de cada movimiento generado. Siempre positivo.</summary>
    public decimal Amount { get; set; }

    /// <summary>Descripción que llevará cada movimiento generado.</summary>
    public string Description { get; set; } = "";

    public RecurrenceFrequency Frequency { get; set; }

    /// <summary>Primera fecha de la serie. Su día del mes fija el día de las repeticiones mensuales.</summary>
    public DateOnly StartDate { get; set; }

    /// <summary>Última fecha en la que puede generarse un movimiento (incluida). Null = sin fin.</summary>
    public DateOnly? EndDate { get; set; }

    /// <summary>Próxima fecha pendiente de generar.</summary>
    public DateOnly NextDate { get; set; }

    /// <summary>Si es false, la serie está en pausa y no genera nada.</summary>
    public bool Active { get; set; } = true;

    /// <summary>Momento (UTC) de la última generación, para diagnóstico.</summary>
    public DateTime? LastGeneratedAt { get; set; }
}
