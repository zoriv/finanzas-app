using Finanzas.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finanzas.Infrastructure.Persistence.Configurations;

/// <summary>Tabla <c>accounts</c>.</summary>
internal sealed class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> e)
    {
        e.ToTable("accounts");
        e.Property(x => x.Name).HasMaxLength(80);
        e.Property(x => x.Currency).HasMaxLength(3);
        // Los enumerados se guardan como texto: la base de datos es legible desde phpMyAdmin
        // y reordenar el enum no corrompe los datos.
        e.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
        e.OwnedByUser();
    }
}
