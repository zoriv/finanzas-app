using Finanzas.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finanzas.Infrastructure.Persistence.Configurations;

/// <summary>Tabla <c>categories</c>.</summary>
internal sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> e)
    {
        e.ToTable("categories");
        e.Property(x => x.Name).HasMaxLength(60);
        e.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        e.Property(x => x.Color).HasMaxLength(9);
        e.OwnedByUser();
        // Un usuario no puede tener dos categorías con el mismo nombre y tipo.
        e.HasIndex(x => new { x.UserId, x.Name, x.Kind }).IsUnique();
    }
}
