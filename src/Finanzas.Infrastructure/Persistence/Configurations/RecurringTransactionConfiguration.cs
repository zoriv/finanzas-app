using Finanzas.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finanzas.Infrastructure.Persistence.Configurations;

/// <summary>Tabla <c>recurring_transactions</c>.</summary>
internal sealed class RecurringTransactionConfiguration : IEntityTypeConfiguration<RecurringTransaction>
{
    public void Configure(EntityTypeBuilder<RecurringTransaction> e)
    {
        e.ToTable("recurring_transactions");
        e.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
        e.Property(x => x.Frequency).HasConversion<string>().HasMaxLength(20);
        e.Property(x => x.Description).HasMaxLength(200);

        // Token de concurrencia optimista: si dos procesos generan la misma serie a la vez, el segundo
        // en guardar recibe DbUpdateConcurrencyException y se descartan sus movimientos duplicados.
        e.Property(x => x.NextDate).IsConcurrencyToken();

        e.HasOne(x => x.Account).WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Cascade);
        e.HasOne(x => x.TargetAccount).WithMany().HasForeignKey(x => x.TargetAccountId).OnDelete(DeleteBehavior.Cascade);
        e.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.SetNull);
        e.OwnedByUser();

        // La tarea en segundo plano busca series activas con fecha vencida.
        e.HasIndex(x => new { x.Active, x.NextDate });
    }
}
