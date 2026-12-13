using Finanzas.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finanzas.Infrastructure.Persistence.Configurations;

/// <summary>Tabla <c>transaction_attachments</c>.</summary>
internal sealed class TransactionAttachmentConfiguration : IEntityTypeConfiguration<TransactionAttachment>
{
    public void Configure(EntityTypeBuilder<TransactionAttachment> e)
    {
        e.ToTable("transaction_attachments");
        e.Property(x => x.FileName).HasMaxLength(120);
        e.Property(x => x.ContentType).HasMaxLength(50);
        e.Property(x => x.StoredName).HasMaxLength(60);
        e.HasIndex(x => x.StoredName).IsUnique();
        // Al borrar el movimiento se borra el registro. El archivo lo borra el endpoint, o la limpieza periódica
        // de huérfanos si el borrado vino en cascada (al eliminar una cuenta o el usuario).
        e.HasOne(x => x.Transaction).WithMany(t => t.Attachments).HasForeignKey(x => x.TransactionId).OnDelete(DeleteBehavior.Cascade);
        e.OwnedByUser();
    }
}
