using Finanzas.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finanzas.Infrastructure.Persistence.Configurations;

/// <summary>Tabla <c>savings_goals</c>.</summary>
internal sealed class SavingsGoalConfiguration : IEntityTypeConfiguration<SavingsGoal>
{
    public void Configure(EntityTypeBuilder<SavingsGoal> e)
    {
        e.ToTable("savings_goals");
        e.Property(x => x.Name).HasMaxLength(80);
        // Propiedades calculadas en memoria: no tienen columna.
        e.Ignore(x => x.Progress);
        e.Ignore(x => x.Completed);
        e.OwnedByUser();
    }
}
