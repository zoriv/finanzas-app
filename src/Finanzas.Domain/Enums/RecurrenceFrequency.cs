namespace Finanzas.Domain;

/// <summary>Cada cuánto se repite un movimiento recurrente.</summary>
/// <seealso cref="RecurrenceSchedule"/>
public enum RecurrenceFrequency
{
    /// <summary>Cada 7 días.</summary>
    Semanal,

    /// <summary>Cada 14 días.</summary>
    Quincenal,

    /// <summary>Cada mes, el mismo día que la fecha de inicio (o el último día si el mes es más corto).</summary>
    Mensual,

    /// <summary>Cada 3 meses, con la misma regla de día que <see cref="Mensual"/>.</summary>
    Trimestral,

    /// <summary>Cada año, en la misma fecha (el 29 de febrero pasa al 28 en años no bisiestos).</summary>
    Anual
}
