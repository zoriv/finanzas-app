using Finanzas.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finanzas.Infrastructure.Persistence.Configurations;

/// <summary>Tabla <c>transactions</c>.</summary>
internal sealed class TransactionConfiguration : IEntityTypeConfiguration<Transaction>
{
    public void Configure(EntityTypeBuilder<Transaction> e)
    {
        e.ToTable("transactions");
        e.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
        e.Property(x => x.Description).HasMaxLength(200);

        // Al borrar una cuenta se borran sus movimientos, tanto si es el origen como si es el destino.
        e.HasOne(x => x.Account).WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Cascade);
        e.HasOne(x => x.TargetAccount).WithMany().HasForeignKey(x => x.TargetAccountId).OnDelete(DeleteBehavior.Cascade);

        // Al borrar una categoría, sus movimientos se conservan sin categoría.
        e.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.SetNull);

        // Al borrar una serie recurrente, los movimientos ya generados se conservan.
        e.HasOne<RecurringTransaction>().WithMany().HasForeignKey(x => x.RecurringTransactionId).OnDelete(DeleteBehavior.SetNull);

        // Casi todas las consultas filtran u ordenan por fecha.
        e.HasIndex(x => x.Date);
    }
}
