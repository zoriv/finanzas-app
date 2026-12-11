namespace Finanzas.Domain;

/// <summary>Cálculo de las fechas de un movimiento recurrente.</summary>
public static class RecurrenceSchedule
{
    /// <summary>
    /// Límite de seguridad de fechas generadas en una sola llamada. Evita crear miles de movimientos
    /// si alguien registra una serie semanal con fecha de inicio muy antigua.
    /// </summary>
    public const int MaxOccurrencesPerRun = 400;

    /// <summary>
    /// Fecha siguiente a <paramref name="current"/> según la frecuencia.
    /// </summary>
    /// <param name="current">Fecha de la repetición actual.</param>
    /// <param name="frequency">Frecuencia de la serie.</param>
    /// <param name="anchorDay">
    /// Día del mes de la fecha de inicio (1-31). En frecuencias mensuales, trimestrales y anuales se intenta
    /// volver siempre a ese día. Así una serie que empieza el 31 de enero cae el 28/29 de febrero y vuelve al
    /// 31 de marzo, en lugar de quedarse en el día 28 para siempre.
    /// </param>
    public static DateOnly Next(DateOnly current, RecurrenceFrequency frequency, int anchorDay) => frequency switch
    {
        RecurrenceFrequency.Semanal => current.AddDays(7),
        RecurrenceFrequency.Quincenal => current.AddDays(14),
        RecurrenceFrequency.Mensual => AddMonthsAnchored(current, 1, anchorDay),
        RecurrenceFrequency.Trimestral => AddMonthsAnchored(current, 3, anchorDay),
        RecurrenceFrequency.Anual => AddMonthsAnchored(current, 12, anchorDay),
        _ => throw new ArgumentOutOfRangeException(nameof(frequency), frequency, "Frecuencia no soportada.")
    };

    /// <summary>
    /// Fechas pendientes de la serie desde <see cref="RecurringTransaction.NextDate"/> hasta
    /// <paramref name="upTo"/> (incluida), sin pasar de <see cref="RecurringTransaction.EndDate"/>.
    /// </summary>
    /// <returns>Las fechas en orden ascendente; como mucho <see cref="MaxOccurrencesPerRun"/>.</returns>
    public static IReadOnlyList<DateOnly> DueDates(RecurringTransaction r, DateOnly upTo)
    {
        var result = new List<DateOnly>();
        if (!r.Active) return result;

        var limit = r.EndDate is { } end && end < upTo ? end : upTo;
        for (var d = r.NextDate; d <= limit && result.Count < MaxOccurrencesPerRun; d = Next(d, r.Frequency, r.StartDate.Day))
            result.Add(d);
        return result;
    }

    /// <summary>
    /// Próximas <paramref name="count"/> fechas a partir de <see cref="RecurringTransaction.NextDate"/>,
    /// para mostrarlas en la interfaz. No modifica la serie.
    /// </summary>
    public static IReadOnlyList<DateOnly> Upcoming(RecurringTransaction r, int count)
    {
        var result = new List<DateOnly>();
        if (!r.Active) return result;
        for (var d = r.NextDate; result.Count < count && (r.EndDate is null || d <= r.EndDate); d = Next(d, r.Frequency, r.StartDate.Day))
            result.Add(d);
        return result;
    }

    /// <summary>Suma meses y ajusta el día al ancla, o al último día del mes si este es más corto.</summary>
    private static DateOnly AddMonthsAnchored(DateOnly date, int months, int anchorDay)
    {
        var first = new DateOnly(date.Year, date.Month, 1).AddMonths(months);
        var day = Math.Min(Math.Clamp(anchorDay, 1, 31), DateTime.DaysInMonth(first.Year, first.Month));
        return new DateOnly(first.Year, first.Month, day);
    }
}
