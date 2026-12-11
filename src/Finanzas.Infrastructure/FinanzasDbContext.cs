using Finanzas.Domain;
using Microsoft.EntityFrameworkCore;

namespace Finanzas.Infrastructure;

public class FinanzasDbContext(DbContextOptions<FinanzasDbContext> options) : DbContext(options)
{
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
        b.Entity<Account>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(80);
            e.Property(x => x.Currency).HasMaxLength(3);
            e.Property(x => x.Type).HasConversion<string>();
        });

        b.Entity<Category>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(60);
            e.Property(x => x.Kind).HasConversion<string>();
            e.HasIndex(x => new { x.Name, x.Kind }).IsUnique();
        });

        b.Entity<Transaction>(e =>
        {
            e.Property(x => x.Type).HasConversion<string>();
            e.Property(x => x.Description).HasMaxLength(200);
            e.HasOne(x => x.Account).WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.TargetAccount).WithMany().HasForeignKey(x => x.TargetAccountId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => x.Date);
        });

        b.Entity<Budget>(e =>
        {
            e.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.CategoryId, x.Year, x.Month }).IsUnique();
        });

        b.Entity<SavingsGoal>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(80);
            e.Ignore(x => x.Progress);
            e.Ignore(x => x.Completed);
        });
    }
}
