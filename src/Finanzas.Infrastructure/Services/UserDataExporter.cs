using Microsoft.EntityFrameworkCore;

namespace Finanzas.Infrastructure.Services;

/// <summary>
/// Copia completa de los datos de un usuario, para el derecho de acceso y portabilidad del RGPD (arts. 15 y 20).
/// </summary>
/// <remarks>Incluye todos sus registros, pero no datos internos de seguridad (hash de contraseña, sellos…).</remarks>
public sealed record UserDataExport(
    DateTime ExportedAtUtc,
    string? Email,
    object Accounts,
    object Categories,
    object Transactions,
    object Budgets,
    object SavingsGoals,
    object RecurringTransactions,
    object CategoryRules,
    object ActivityLog,
    object Attachments);

/// <summary>Genera la exportación de datos del usuario de la sesión.</summary>
public sealed class UserDataExporter(FinanzasDbContext db)
{
    /// <summary>Reúne todos los datos del usuario actual en un único objeto serializable a JSON.</summary>
    /// <param name="email">Email del usuario, incluido para identificar la exportación.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <remarks>
    /// Se proyecta a objetos anónimos para no exponer <c>UserId</c> ni las propiedades de navegación,
    /// que provocarían referencias circulares al serializar.
    /// </remarks>
    public async Task<UserDataExport> ExportAsync(string? email, CancellationToken ct = default) => new(
        DateTime.UtcNow,
        email,
        await db.Accounts.AsNoTracking().OrderBy(x => x.Id)
            .Select(x => new { x.Id, x.Name, x.Type, x.Currency, x.InitialBalance, x.CreatedAt, x.Archived }).ToListAsync(ct),
        await db.Categories.AsNoTracking().OrderBy(x => x.Id)
            .Select(x => new { x.Id, x.Name, x.Kind, x.Color }).ToListAsync(ct),
        await db.Transactions.AsNoTracking().OrderBy(x => x.Date).ThenBy(x => x.Id)
            .Select(x => new { x.Id, x.Date, x.Type, x.Amount, x.Description, x.AccountId, x.TargetAccountId, x.CategoryId, x.RecurringTransactionId })
            .ToListAsync(ct),
        await db.Budgets.AsNoTracking().OrderBy(x => x.Year).ThenBy(x => x.Month)
            .Select(x => new { x.Id, x.CategoryId, x.Year, x.Month, x.Limit }).ToListAsync(ct),
        await db.SavingsGoals.AsNoTracking().OrderBy(x => x.Id)
            .Select(x => new { x.Id, x.Name, x.TargetAmount, x.CurrentAmount, x.Deadline }).ToListAsync(ct),
        await db.RecurringTransactions.AsNoTracking().OrderBy(x => x.Id)
            .Select(x => new { x.Id, x.Description, x.Type, x.Amount, x.Frequency, x.StartDate, x.EndDate, x.NextDate, x.Active, x.AccountId, x.TargetAccountId, x.CategoryId })
            .ToListAsync(ct),
        await db.CategoryRules.AsNoTracking().OrderBy(x => x.Priority)
            .Select(x => new { x.Id, x.Pattern, x.MatchType, x.CategoryId, x.Priority, x.Enabled }).ToListAsync(ct),
        await db.AuditLog.AsNoTracking().OrderBy(x => x.At).ThenBy(x => x.Id)
            .Select(x => new { x.At, x.Action, x.EntityType, x.EntityId, x.Summary, x.Automatic }).ToListAsync(ct),
        // Solo los datos de los adjuntos; los archivos se descargan uno a uno desde cada movimiento.
        await db.TransactionAttachments.AsNoTracking().OrderBy(x => x.Id)
            .Select(x => new { x.Id, x.TransactionId, x.FileName, x.ContentType, x.Size, x.UploadedAt }).ToListAsync(ct));
}
