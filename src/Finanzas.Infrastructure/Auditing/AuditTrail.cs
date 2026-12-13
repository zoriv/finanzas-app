using System.Globalization;
using Finanzas.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Finanzas.Infrastructure.Auditing;

/// <summary>
/// Convierte los cambios pendientes del <see cref="ChangeTracker"/> en entradas del registro de actividad.
/// </summary>
/// <remarks>
/// <para>Se usa en dos pasos porque los registros nuevos no tienen Id hasta que se guardan:</para>
/// <list type="number">
///   <item><see cref="Capture"/>, antes de guardar: anota qué cambia, de quién es y cómo describirlo.</item>
///   <item><see cref="Build"/>, después de guardar: crea las <see cref="AuditEntry"/> ya con los Id definitivos.</item>
/// </list>
/// <para>
/// Solo se registran cambios que el usuario puede reconocer: los campos internos (<c>NextDate</c> de las series,
/// fechas técnicas, propietario…) se ignoran, y una modificación que solo toca esos campos no genera entrada.
/// Cuando un mismo guardado crea o borra muchos registros del mismo tipo (una importación, los datos de ejemplo),
/// se resumen en una sola entrada para no inundar el historial.
/// </para>
/// </remarks>
public static class AuditTrail
{
    /// <summary>A partir de este número de cambios iguales en un guardado, se resumen en una sola entrada.</summary>
    public const int SummarizeFrom = 10;

    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");

    /// <summary>Nombre en singular, plural y si es femenino, por tipo auditado.</summary>
    private static readonly Dictionary<Type, (string Singular, string Plural, bool Feminine)> Names = new()
    {
        [typeof(Transaction)] = ("Movimiento", "movimientos", false),
        [typeof(Account)] = ("Cuenta", "cuentas", true),
        [typeof(Category)] = ("Categoría", "categorías", true),
        [typeof(Budget)] = ("Presupuesto", "presupuestos", false),
        [typeof(SavingsGoal)] = ("Meta", "metas", true),
        [typeof(RecurringTransaction)] = ("Serie recurrente", "series recurrentes", true),
        [typeof(CategoryRule)] = ("Regla", "reglas", true),
        [typeof(TransactionAttachment)] = ("Adjunto", "adjuntos", false),
    };

    /// <summary>Etiqueta en español de cada campo visible. Los que no están aquí no se registran.</summary>
    private static readonly Dictionary<string, string> Labels = new()
    {
        ["Name"] = "Nombre", ["Amount"] = "Importe", ["Description"] = "Descripción", ["Date"] = "Fecha",
        ["Type"] = "Tipo", ["CategoryId"] = "Categoría", ["AccountId"] = "Cuenta", ["TargetAccountId"] = "Cuenta destino",
        ["InitialBalance"] = "Saldo inicial", ["Currency"] = "Moneda", ["Archived"] = "Archivada", ["Color"] = "Color",
        ["Kind"] = "Tipo", ["Limit"] = "Límite", ["Year"] = "Año", ["Month"] = "Mes", ["TargetAmount"] = "Objetivo",
        ["CurrentAmount"] = "Ahorrado", ["Deadline"] = "Fecha límite", ["Frequency"] = "Frecuencia",
        ["StartDate"] = "Inicio", ["EndDate"] = "Fin", ["Active"] = "Activa", ["Pattern"] = "Texto",
        ["MatchType"] = "Coincidencia", ["Priority"] = "Prioridad", ["Enabled"] = "Activada",
    };

    /// <summary>Claves foráneas: se dice que cambiaron, pero no se muestran sus Id (no le dicen nada al usuario).</summary>
    private static readonly HashSet<string> ForeignKeys = ["CategoryId", "AccountId", "TargetAccountId"];

    /// <summary>Campos de dinero, que se muestran con dos decimales y el símbolo del euro.</summary>
    private static readonly HashSet<string> Money = ["Amount", "InitialBalance", "Limit", "TargetAmount", "CurrentAmount"];

    /// <summary>Cambio anotado antes de guardar.</summary>
    public sealed record Pending(
        AuditAction Action, Type Type, string? OwnerId, string Name, string Details, Func<int?> GetId);

    /// <summary>¿Se registra este tipo de entidad?</summary>
    public static bool IsAudited(Type t) => Names.ContainsKey(t);

    /// <summary>Anota los cambios pendientes del contexto. Debe llamarse antes de <c>SaveChanges</c>.</summary>
    /// <param name="ownerOfAccount">
    /// Propietario de una cuenta por su Id. Hace falta para los movimientos, que no guardan el usuario directamente.
    /// </param>
    public static List<Pending> Capture(ChangeTracker tracker, Func<int, string?> ownerOfAccount)
    {
        var result = new List<Pending>();
        // ToList: ownerOfAccount puede lanzar una consulta y no conviene hacerlo mientras se recorre el ChangeTracker.
        foreach (var entry in tracker.Entries().ToList())
        {
            if (!IsAudited(entry.Metadata.ClrType)) continue;
            var action = entry.State switch
            {
                EntityState.Added => AuditAction.Creado,
                EntityState.Modified => AuditAction.Modificado,
                EntityState.Deleted => AuditAction.Borrado,
                _ => (AuditAction?)null,
            };
            if (action is null) continue;

            var details = action == AuditAction.Modificado ? DescribeChanges(entry) : "";
            if (action == AuditAction.Modificado && details.Length == 0) continue; // solo cambiaron campos internos

            var owner = entry.Entity switch
            {
                IUserOwned o => o.UserId,
                Transaction t => ownerOfAccount(t.AccountId),
                _ => null,
            };
            // Los registros nuevos aún no tienen Id: se lee después de guardar.
            var idProperty = entry.Property("Id");
            var knownId = action == AuditAction.Creado ? null : idProperty.CurrentValue as int?;
            result.Add(new Pending(action.Value, entry.Metadata.ClrType, owner, NameOf(entry.Entity), details,
                () => knownId ?? idProperty.CurrentValue as int?));
        }
        return result;
    }

    /// <summary>Crea las entradas a partir de lo anotado. Debe llamarse después de <c>SaveChanges</c>.</summary>
    public static List<AuditEntry> Build(IEnumerable<Pending> pending, DateTime nowUtc, bool automatic)
    {
        var entries = new List<AuditEntry>();
        // Sin propietario conocido no hay a quién mostrárselo; un tipo no auditado no debería llegar aquí, pero se descarta.
        foreach (var group in pending.Where(p => !string.IsNullOrEmpty(p.OwnerId) && IsAudited(p.Type)).GroupBy(p => (p.OwnerId, p.Action, p.Type)))
        {
            var (singular, plural, feminine) = Names[group.Key.Type];
            var items = group.ToList();
            if (items.Count >= SummarizeFrom && group.Key.Action != AuditAction.Modificado)
            {
                var verb = group.Key.Action == AuditAction.Creado ? "cread" : "borrad"; // + "os" / "as"
                entries.Add(New(group.Key.OwnerId!, group.Key.Action, singular, null,
                    $"{items.Count} {plural} {verb}{(feminine ? "as" : "os")} a la vez", nowUtc, automatic));
                continue;
            }
            foreach (var p in items)
            {
                var summary = p.Details.Length > 0 ? $"{p.Name} · {p.Details}" : p.Name;
                entries.Add(New(p.OwnerId!, p.Action, singular, p.GetId(), summary, nowUtc, automatic));
            }
        }
        return entries;
    }

    private static AuditEntry New(string owner, AuditAction action, string type, int? id, string summary, DateTime at, bool automatic) => new()
    {
        UserId = owner, Action = action, EntityType = type, EntityId = id, At = at, Automatic = automatic,
        Summary = summary.Length <= 500 ? summary : summary[..497] + "…",
    };

    /// <summary>Nombre corto para reconocer el registro en el historial.</summary>
    public static string NameOf(object entity) => entity switch
    {
        Transaction t => $"{Quote(t.Description, "Sin descripción")} ({Format("Amount", t.Amount)})",
        Account a => Quote(a.Name),
        Category c => Quote(c.Name),
        SavingsGoal g => Quote(g.Name),
        RecurringTransaction r => $"{Quote(r.Description, "Sin descripción")} ({Format("Amount", r.Amount)})",
        CategoryRule r => Quote(r.Pattern),
        Budget b => $"{b.Month:00}/{b.Year} ({Format("Limit", b.Limit)})",
        TransactionAttachment a => Quote(a.FileName),
        _ => "",
    };

    /// <summary>"Importe: 50,00 € → 60,00 €; Categoría cambiada". Vacío si no cambió ningún campo visible.</summary>
    private static string DescribeChanges(EntityEntry entry)
    {
        var parts = new List<string>();
        foreach (var p in entry.Properties)
        {
            var name = p.Metadata.Name;
            if (!p.IsModified || !Labels.TryGetValue(name, out var label)) continue;
            if (Equals(p.OriginalValue, p.CurrentValue)) continue; // marcado como modificado pero con el mismo valor
            parts.Add(ForeignKeys.Contains(name)
                ? $"{label} cambiada"
                : $"{label}: {Format(name, p.OriginalValue)} → {Format(name, p.CurrentValue)}");
        }
        return string.Join("; ", parts);
    }

    /// <summary>Valor legible: importes con €, fechas dd/mm/aaaa, booleanos sí/no, textos entre comillas y cortos.</summary>
    public static string Format(string property, object? value) => value switch
    {
        null => "—",
        decimal d when Money.Contains(property) => d.ToString("N2", Es) + " €",
        decimal d => d.ToString("N2", Es),
        bool b => b ? "sí" : "no",
        DateOnly d => d.ToString("dd/MM/yyyy", Es),
        string s => Quote(s, "—"),
        _ => Convert.ToString(value, Es) ?? "",
    };

    private static string Quote(string? s, string empty = "")
    {
        if (string.IsNullOrWhiteSpace(s)) return empty;
        s = s.Trim();
        return $"«{(s.Length <= 40 ? s : s[..39] + "…")}»";
    }
}
