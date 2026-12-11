using Finanzas.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Finanzas.Infrastructure.Services;

/// <summary>Convierte las series recurrentes vencidas en movimientos reales.</summary>
public sealed class RecurringTransactionService(FinanzasDbContext db, ILogger<RecurringTransactionService> logger)
{
    /// <summary>
    /// Genera los movimientos pendientes hasta <paramref name="today"/> (incluido).
    /// </summary>
    /// <param name="today">Fecha de referencia; se pasa como parámetro para poder probarlo con fechas fijas.</param>
    /// <param name="allUsers">
    /// True para procesar las series de todos los usuarios, ignorando el filtro por usuario. Solo debe usarlo la
    /// tarea en segundo plano. False para procesar solo las del usuario de la sesión.
    /// </param>
    /// <param name="ct">Token de cancelación.</param>
    /// <returns>Número de movimientos creados.</returns>
    /// <remarks>
    /// Cada serie se guarda por separado. Si otra instancia de la aplicación ya la procesó (conflicto de
    /// concurrencia en <see cref="RecurringTransaction.NextDate"/>), se descarta lo de esta serie y se sigue con
    /// la siguiente. Así nunca se crean movimientos duplicados.
    /// </remarks>
    public async Task<int> GenerateDueAsync(DateOnly today, bool allUsers, CancellationToken ct = default)
    {
        var query = allUsers ? db.RecurringTransactions.IgnoreQueryFilters() : db.RecurringTransactions;
        var due = await query
            .Where(r => r.Active && r.NextDate <= today)
            .OrderBy(r => r.Id)
            .ToListAsync(ct);

        var created = 0;
        foreach (var series in due)
        {
            var dates = RecurrenceSchedule.DueDates(series, today);
            foreach (var date in dates)
            {
                db.Transactions.Add(new Transaction
                {
                    AccountId = series.AccountId,
                    TargetAccountId = series.TargetAccountId,
                    CategoryId = series.CategoryId,
                    Type = series.Type,
                    Amount = series.Amount,
                    Description = series.Description,
                    Date = date,
                    RecurringTransactionId = series.Id
                });
            }

            // Avanza a la siguiente fecha pendiente. Si se ha superado la fecha de fin, la serie termina.
            var next = dates.Count > 0
                ? RecurrenceSchedule.Next(dates[^1], series.Frequency, series.StartDate.Day)
                : series.NextDate;
            series.NextDate = next;
            series.LastGeneratedAt = DateTime.UtcNow;
            if (series.EndDate is { } end && next > end) series.Active = false;

            try
            {
                await db.SaveChangesAsync(ct);
                created += dates.Count;
            }
            catch (DbUpdateConcurrencyException)
            {
                // Otra instancia ganó: deshacemos lo pendiente de esta serie y continuamos.
                logger.LogInformation("La serie recurrente {SeriesId} ya la procesó otra instancia; se omite.", series.Id);
                foreach (var entry in db.ChangeTracker.Entries().Where(e => e.State != EntityState.Unchanged).ToList())
                    entry.State = EntityState.Detached;
            }
        }

        if (created > 0)
            logger.LogInformation("Generados {Count} movimientos recurrentes de {Series} series.", created, due.Count);
        return created;
    }
}
