using Finanzas.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finanzas.Infrastructure.Persistence.Configurations;

/// <summary>Tabla <c>budgets</c>.</summary>
internal sealed class BudgetConfiguration : IEntityTypeConfiguration<Budget>
{
    public void Configure(EntityTypeBuilder<Budget> e)
    {
        e.ToTable("budgets");
        e.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Cascade);
        e.OwnedByUser();
        // Un único presupuesto por categoría y mes. La categoría ya es de un usuario concreto,
        // así que no hace falta incluir UserId en el índice.
        e.HasIndex(x => new { x.CategoryId, x.Year, x.Month }).IsUnique();
    }
}
