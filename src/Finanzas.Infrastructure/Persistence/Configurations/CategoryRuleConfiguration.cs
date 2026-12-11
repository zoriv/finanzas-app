using Finanzas.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finanzas.Infrastructure.Persistence.Configurations;

/// <summary>Tabla <c>category_rules</c>.</summary>
internal sealed class CategoryRuleConfiguration : IEntityTypeConfiguration<CategoryRule>
{
    public void Configure(EntityTypeBuilder<CategoryRule> e)
    {
        e.ToTable("category_rules");
        e.Property(x => x.Pattern).HasMaxLength(100);
        e.Property(x => x.MatchType).HasConversion<string>().HasMaxLength(20);
        // Al borrar la categoría destino, la regla deja de tener sentido y se borra con ella.
        e.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Cascade);
        e.OwnedByUser();
    }
}
