using Finanzas.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finanzas.Infrastructure.Persistence.Configurations;

/// <summary>Tabla <c>audit_log</c>.</summary>
internal sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> e)
    {
        e.ToTable("audit_log");
        e.Property(x => x.Action).HasConversion<string>().HasMaxLength(20);
        e.Property(x => x.EntityType).HasMaxLength(40);
        e.Property(x => x.Summary).HasMaxLength(500);
        // La consulta habitual es "lo último del usuario" ordenado por Id. El índice de UserId que crea OwnedByUser
        // basta: en InnoDB todo índice secundario incluye la clave primaria, así que ya está ordenado por (UserId, Id).
        e.OwnedByUser();
    }
}
