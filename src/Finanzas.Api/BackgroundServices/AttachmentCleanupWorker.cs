using Finanzas.Infrastructure;
using Finanzas.Infrastructure.Services;

namespace Finanzas.Api.BackgroundServices;

/// <summary>
/// Borra cada 6 horas los archivos adjuntos que ya no tienen registro (ver <see cref="AttachmentStorage.DeleteOrphansAsync"/>).
/// </summary>
/// <remarks>
/// Hace falta porque al borrar una cuenta o un usuario la base de datos elimina en cascada sus movimientos y adjuntos
/// sin pasar por la aplicación, y los archivos se quedarían en el disco. Se desactiva con
/// <c>Attachments:CleanupEnabled=false</c>.
/// </remarks>
public sealed class AttachmentCleanupWorker(
    IServiceScopeFactory scopes, AttachmentStorage storage, ILogger<AttachmentCleanupWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(6));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var deleted = await storage.DeleteOrphansAsync(scope.ServiceProvider.GetRequiredService<FinanzasDbContext>(), stoppingToken);
                if (deleted > 0) logger.LogInformation("Borrados {Cantidad} adjuntos huérfanos.", deleted);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error al limpiar adjuntos huérfanos; se reintentará en 6 horas.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
