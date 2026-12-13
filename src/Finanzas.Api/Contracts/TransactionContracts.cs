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
/// <param name="AttachmentCount">Número de tickets o facturas adjuntos.</param>
public record TransactionView(
    int Id, DateOnly Date, TransactionType Type, decimal Amount, string Description,
    int AccountId, string AccountName, int? TargetAccountId, string? TargetAccountName,
    int? CategoryId, string? CategoryName, string? CategoryColor, int? RecurringTransactionId, int AttachmentCount = 0);

/// <summary>Adjunto de un movimiento. El archivo se descarga en <c>GET /api/attachments/{Id}</c>.</summary>
/// <param name="ContentType">Tipo detectado por el contenido: image/jpeg, image/png, image/webp o application/pdf.</param>
/// <param name="Size">Tamaño en bytes.</param>
public record AttachmentView(int Id, string FileName, string ContentType, long Size, DateTime UploadedAt);

/// <summary>Una página de movimientos (GET /api/transactions/page).</summary>
/// <param name="Items">Movimientos de esta página, del más reciente al más antiguo.</param>
/// <param name="NextCursor">
/// Cursor para pedir la página siguiente, o <c>null</c> si no hay más. Es opaco: se reenvía tal cual en <c>?cursor=</c>.
/// </param>
/// <param name="Total">Número de movimientos que cumplen los filtros (todas las páginas).</param>
/// <param name="TotalIncome">Suma de ingresos que cumplen los filtros (todas las páginas).</param>
/// <param name="TotalExpenses">Suma de gastos que cumplen los filtros (todas las páginas).</param>
public record TransactionPage(
    IReadOnlyList<TransactionView> Items, string? NextCursor, int Total, decimal TotalIncome, decimal TotalExpenses);
