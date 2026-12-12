using Finanzas.Domain;
using Finanzas.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Finanzas.Api.Endpoints;

/// <summary>
/// Registro de actividad del usuario: <c>/api/activity</c>. Solo lectura; las entradas las crea
/// <see cref="FinanzasDbContext"/> al guardar cualquier cambio.
/// </summary>
public static class ActivityEndpoints
{
    public static RouteGroupBuilder MapActivity(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/activity").WithTags("Actividad");

        /// Entradas más recientes primero. Para paginar se pasa en <c>before</c> el <c>nextBefore</c> de la respuesta
        /// anterior (el Id crece con el tiempo, así que sirve de cursor). Se puede filtrar por tipo ("Movimiento"…).
        g.MapGet("/", async (FinanzasDbContext db, long? before, int? size, string? type) =>
        {
            var pageSize = Math.Clamp(size ?? 30, 1, 100);
            var query = db.AuditLog.AsNoTracking();
            if (before is not null) query = query.Where(x => x.Id < before);
            if (!string.IsNullOrWhiteSpace(type)) query = query.Where(x => x.EntityType == type);

            var rows = await query.OrderByDescending(x => x.Id).Take(pageSize + 1)
                .Select(x => new ActivityView(x.Id, x.At, x.Action, x.EntityType, x.EntityId, x.Summary, x.Automatic))
                .ToListAsync();
            var hasMore = rows.Count > pageSize;
            if (hasMore) rows.RemoveAt(rows.Count - 1);
            return new ActivityPage(rows, hasMore ? rows[^1].Id : null);
        });

        return api;
    }
}
