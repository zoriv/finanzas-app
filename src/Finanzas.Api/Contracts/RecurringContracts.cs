using Finanzas.Domain;

namespace Finanzas.Api;

/// <summary>Datos para crear o editar una serie recurrente.</summary>
/// <param name="StartDate">Primera fecha. Si es pasada, al guardar se generan los movimientos pendientes hasta hoy.</param>
/// <param name="EndDate">Última fecha posible (incluida), o null para que no termine.</param>
public record RecurringInput(
    int AccountId, TransactionType Type, decimal Amount, string? Description,
    int? CategoryId, int? TargetAccountId, RecurrenceFrequency Frequency,
    DateOnly StartDate, DateOnly? EndDate);

/// <summary>Serie recurrente con nombres resueltos y sus próximas fechas.</summary>
/// <param name="NextDates">Las 3 próximas fechas en las que se generará un movimiento.</param>
public record RecurringView(
    int Id, string Description, TransactionType Type, decimal Amount, RecurrenceFrequency Frequency,
    DateOnly StartDate, DateOnly? EndDate, DateOnly NextDate, bool Active,
    int AccountId, string AccountName, int? TargetAccountId, string? TargetAccountName,
    int? CategoryId, string? CategoryName, string? CategoryColor,
    IReadOnlyList<DateOnly> NextDates);

/// <summary>Próximo cargo o abono previsto, para el resumen.</summary>
public record UpcomingRecurring(int RecurringId, DateOnly Date, string Description, TransactionType Type, decimal Amount);

/// <summary>Resultado de generar movimientos pendientes.</summary>
public record GenerationResult(int Created);
