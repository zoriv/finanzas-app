using Finanzas.Domain;

namespace Finanzas.Api;

/// <summary>Datos para crear o editar un movimiento.</summary>
/// <param name="AccountId">Cuenta de origen (debe ser del usuario).</param>
/// <param name="Type">Ingreso, gasto o transferencia.</param>
/// <param name="Amount">Importe positivo; se redondea a 2 decimales.</param>
/// <param name="Date">Fecha contable.</param>
/// <param name="Description">Texto libre (máx. 200).</param>
/// <param name="CategoryId">
/// Categoría opcional. Si falta en un ingreso o gasto nuevo, se intenta asignar con las reglas de categorización.
/// </param>
/// <param name="TargetAccountId">Solo para transferencias: cuenta destino.</param>
public record TransactionInput(
    int AccountId, TransactionType Type, decimal Amount, DateOnly Date,
    string? Description, int? CategoryId, int? TargetAccountId);

/// <summary>Movimiento con los nombres de cuenta y categoría ya resueltos, listo para mostrar.</summary>
/// <param name="RecurringTransactionId">Serie recurrente que lo generó, si la hay.</param>
public record TransactionView(
    int Id, DateOnly Date, TransactionType Type, decimal Amount, string Description,
    int AccountId, string AccountName, int? TargetAccountId, string? TargetAccountName,
    int? CategoryId, string? CategoryName, string? CategoryColor, int? RecurringTransactionId);
