using Finanzas.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Finanzas.Infrastructure;

public class FinanzasDbContext(DbContextOptions<FinanzasDbContext> options, ICurrentUser currentUser)
    : IdentityDbContext<IdentityUser>(options)
{
    /// <summary>Usuario al que se limitan todas las consultas. Sin usuario, las consultas no devuelven nada.</summary>
    public string? CurrentUserId => currentUser.UserId;

    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<Budget> Budgets => Set<Budget>();
    public DbSet<SavingsGoal> SavingsGoals => Set<SavingsGoal>();

    protected override void ConfigureConventions(ModelConfigurationBuilder c)
    {
        // Importes monetarios: DECIMAL(18,2) en MySQL/MariaDB.
        c.Properties<decimal>().HavePrecision(18, 2);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b); // tablas de Identity

        b.Entity<Account>(e =>
        {
            e.ToTable("accounts");
            e.Property(x => x.Name).HasMaxLength(80);
            e.Property(x => x.Currency).HasMaxLength(3);
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
            OwnedByUser(e);
            e.HasQueryFilter(x => x.UserId == CurrentUserId);
        });

        b.Entity<Category>(e =>
        {
            e.ToTable("categories");
            e.Property(x => x.Name).HasMaxLength(60);
            e.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Color).HasMaxLength(9);
            OwnedByUser(e);
            e.HasIndex(x => new { x.UserId, x.Name, x.Kind }).IsUnique();
            e.HasQueryFilter(x => x.UserId == CurrentUserId);
        });

        b.Entity<Transaction>(e =>
        {
            e.ToTable("transactions");
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Description).HasMaxLength(200);
            e.HasOne(x => x.Account).WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.TargetAccount).WithMany().HasForeignKey(x => x.TargetAccountId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => x.Date);
            // Un movimiento pertenece al dueño de su cuenta de origen.
            e.HasQueryFilter(x => x.Account!.UserId == CurrentUserId);
        });

        b.Entity<Budget>(e =>
        {
            e.ToTable("budgets");
            e.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Cascade);
            OwnedByUser(e);
            e.HasIndex(x => new { x.CategoryId, x.Year, x.Month }).IsUnique();
            e.HasQueryFilter(x => x.UserId == CurrentUserId);
        });

        b.Entity<SavingsGoal>(e =>
        {
            e.ToTable("savings_goals");
            e.Property(x => x.Name).HasMaxLength(80);
            e.Ignore(x => x.Progress);
            e.Ignore(x => x.Completed);
            OwnedByUser(e);
            e.HasQueryFilter(x => x.UserId == CurrentUserId);
        });
    }

    /// <summary>Columna UserId con clave foránea a AspNetUsers: al borrar un usuario se borran sus datos.</summary>
    private static void OwnedByUser<T>(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<T> e) where T : class, IUserOwned
    {
        e.Property(x => x.UserId).HasMaxLength(255).IsRequired();
        e.HasIndex(x => x.UserId);
        e.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        StampOwner();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        StampOwner();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>Asigna el usuario actual a las entidades nuevas e impide cambiar el dueño de las existentes.</summary>
    private void StampOwner()
    {
        foreach (var entry in ChangeTracker.Entries<IUserOwned>())
        {
            if (entry.State == EntityState.Added && string.IsNullOrEmpty(entry.Entity.UserId))
                entry.Entity.UserId = CurrentUserId
                    ?? throw new InvalidOperationException("No hay usuario autenticado para asignar como propietario.");
            else if (entry.State == EntityState.Modified && entry.Property(x => x.UserId).IsModified)
                throw new InvalidOperationException("No se puede cambiar el propietario de un registro.");
        }
    }
}
