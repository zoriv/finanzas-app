namespace Finanzas.Domain;

/// <summary>
/// Registro de actividad: quién creó, modificó o borró qué y cuándo (fase 4.4 del planning).
/// </summary>
/// <remarks>
/// Lo genera automáticamente <c>FinanzasDbContext</c> al guardar cambios; ningún endpoint lo escribe a mano.
/// Solo se puede leer y no se edita nunca: es el historial del usuario. Se borra con la cuenta del usuario (RGPD).
/// </remarks>
public class AuditEntry : IUserOwned
{
    public long Id { get; set; }

    /// <inheritdoc />
    public string UserId { get; set; } = "";

    /// <summary>Momento del cambio, en UTC.</summary>
    public DateTime At { get; set; }

    public AuditAction Action { get; set; }

    /// <summary>Tipo de registro afectado, con su nombre en español: "Movimiento", "Cuenta"…</summary>
    public string EntityType { get; set; } = "";

    /// <summary>Id del registro afectado. Vacío en las entradas que resumen muchos cambios a la vez.</summary>
    public int? EntityId { get; set; }

    /// <summary>
    /// Descripción legible: el nombre del registro y, en las modificaciones, qué campos cambiaron
    /// ("Importe: 50,00 € → 60,00 €"). Máximo 500 caracteres.
    /// </summary>
    public string Summary { get; set; } = "";

    /// <summary>
    /// true si el cambio lo hizo un proceso automático (p. ej. la generación de movimientos recurrentes)
    /// en lugar del propio usuario.
    /// </summary>
    public bool Automatic { get; set; }
}

/// <summary>Tipo de cambio registrado en <see cref="AuditEntry"/>.</summary>
public enum AuditAction
{
    Creado,
    Modificado,
    Borrado,
}
