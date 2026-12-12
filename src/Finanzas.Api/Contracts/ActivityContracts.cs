using Finanzas.Domain;

namespace Finanzas.Api;

/// <summary>Una entrada del registro de actividad del usuario.</summary>
/// <param name="At">Momento del cambio, en UTC.</param>
/// <param name="EntityType">"Movimiento", "Cuenta", "Presupuesto"…</param>
/// <param name="EntityId">Id del registro afectado; vacío si la entrada resume muchos cambios.</param>
/// <param name="Summary">Descripción legible del cambio.</param>
/// <param name="Automatic">true si lo hizo un proceso automático (p. ej. una serie recurrente).</param>
public record ActivityView(long Id, DateTime At, AuditAction Action, string EntityType, int? EntityId, string Summary, bool Automatic);

/// <summary>Página del registro de actividad (GET /api/activity).</summary>
/// <param name="NextBefore">Valor para <c>?before=</c> que devuelve las entradas anteriores, o <c>null</c> si no hay más.</param>
public record ActivityPage(IReadOnlyList<ActivityView> Items, long? NextBefore);
