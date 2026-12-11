using Finanzas.Infrastructure.Services;

namespace Finanzas.Api.BackgroundServices;

/// <summary>
/// Tarea en segundo plano que genera los movimientos recurrentes vencidos de todos los usuarios.
/// </summary>
/// <remarks>
/// <para>Se ejecuta al arrancar y después cada <c>Recurring:IntervalMinutes</c> minutos (60 por defecto).</para>
/// <para>
/// Varias instancias de la aplicación pueden ejecutarla a la vez sin duplicar movimientos, gracias al token de
/// concurrencia de <c>RecurringTransaction.NextDate</c> (ver <see cref="RecurringTransactionService"/>).
/// </para>
/// <para>Se desactiva con <c>Recurring:WorkerEnabled=false</c> (por ejemplo, en los tests).</para>
/// </remarks>
public sealed class RecurringTransactionWorker(
    IServiceScopeFactory scopes, IConfiguration config, ILogger<RecurringTransactionWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromMinutes(Math.Clamp(config.GetValue("Recurring:IntervalMinutes", 60), 1, 24 * 60));
        using var timer = new PeriodicTimer(interval);

        do
        {
            try
            {
                // Un ámbito (scope) nuevo por ejecución: DbContext y servicios son Scoped y no deben vivir para siempre.
                await using var scope = scopes.CreateAsyncScope();
                var generator = scope.ServiceProvider.GetRequiredService<RecurringTransactionService>();
                await generator.GenerateDueAsync(DateOnly.FromDateTime(DateTime.Today), allUsers: true, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break; // la aplicación se está cerrando
            }
            catch (Exception ex)
            {
                // Un fallo puntual (p. ej. la base de datos reiniciándose) no debe tumbar la tarea: se reintenta en el siguiente ciclo.
                logger.LogError(ex, "Error al generar movimientos recurrentes; se reintentará en {Interval}.", interval);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
