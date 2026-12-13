using Finanzas.Domain;
using Finanzas.Infrastructure.Auditing;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Finanzas.Infrastructure;

/// <summary>
/// Contexto de base de datos: tablas de Identity (usuarios) más las de la aplicación.
/// </summary>
/// <remarks>
/// <para>
/// <b>Aislamiento por usuario.</b> Cada entidad de la aplicación tiene un filtro global que la limita al usuario de
/// <see cref="ICurrentUser"/>. Cualquier consulta (listar, buscar por id, borrar…) solo ve los datos de ese
/// usuario, y sin usuario no ve nada. Para saltarse el filtro hay que llamar a <c>IgnoreQueryFilters()</c> de forma
/// explícita; solo lo hacen los procesos de sistema, como la generación de movimientos recurrentes.
/// </para>
/// <para>
/// La configuración de cada tabla está en <c>Persistence/Configurations</c>, una clase por entidad.
/// </para>
/// </remarks>
public class FinanzasDbContext(DbContextOptions<FinanzasDbContext> options, ICurrentUser currentUser)
    : IdentityDbContext<IdentityUser>(options)
{
    /// <summary>
    /// Usuario al que se limitan las consultas. EF Core lo vuelve a leer en cada consulta,
    /// porque los filtros referencian esta propiedad de la instancia.
    /// </summary>
    public string? CurrentUserId => currentUser.UserId;

    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<Budget> Budgets => Set<Budget>();
    public DbSet<SavingsGoal> SavingsGoals => Set<SavingsGoal>();
    public DbSet<RecurringTransaction> RecurringTransactions => Set<RecurringTransaction>();
    public DbSet<CategoryRule> CategoryRules => Set<CategoryRule>();
    public DbSet<AuditEntry> AuditLog => Set<AuditEntry>();
    public DbSet<TransactionAttachment> TransactionAttachments => Set<TransactionAttachment>();

    /// <summary>Evita que el guardado de las propias entradas de auditoría vuelva a auditarse.</summary>
    private bool _savingAudit;

    protected override void ConfigureConventions(ModelConfigurationBuilder c)
    {
        // Todos los importes monetarios: DECIMAL(18,2). Nunca float/double, que no representan bien los céntimos.
        c.Properties<decimal>().HavePrecision(18, 2);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b); // tablas de Identity (AspNetUsers, AspNetRoles…)
        b.ApplyConfigurationsFromAssembly(typeof(FinanzasDbContext).Assembly);

        // Filtros globales por usuario. Tienen que escribirse aquí (y no en las clases de configuración) para que
        // la expresión capture "this" y EF Core use el usuario de la petición actual, no el del primer contexto creado.
        b.Entity<Account>().HasQueryFilter(x => x.UserId == CurrentUserId);
        b.Entity<Category>().HasQueryFilter(x => x.UserId == CurrentUserId);
        b.Entity<Budget>().HasQueryFilter(x => x.UserId == CurrentUserId);
        b.Entity<SavingsGoal>().HasQueryFilter(x => x.UserId == CurrentUserId);
        b.Entity<RecurringTransaction>().HasQueryFilter(x => x.UserId == CurrentUserId);
        b.Entity<CategoryRule>().HasQueryFilter(x => x.UserId == CurrentUserId);
        b.Entity<AuditEntry>().HasQueryFilter(x => x.UserId == CurrentUserId);
        b.Entity<TransactionAttachment>().HasQueryFilter(x => x.UserId == CurrentUserId);
        // Un movimiento pertenece al dueño de su cuenta de origen.
        b.Entity<Transaction>().HasQueryFilter(x => x.Account!.UserId == CurrentUserId);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        StampOwner();
        if (_savingAudit) return base.SaveChanges(acceptAllChangesOnSuccess);

        var pending = AuditTrail.Capture(ChangeTracker, OwnerOfAccount);
        var count = base.SaveChanges(acceptAllChangesOnSuccess);
        if (pending.Count == 0) return count;

        AuditLog.AddRange(AuditTrail.Build(pending, DateTime.UtcNow, automatic: CurrentUserId is null));
        try { _savingAudit = true; base.SaveChanges(true); }
        catch (DbUpdateException) { DiscardPendingAudit(); }
        finally { _savingAudit = false; }
        return count;
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        StampOwner();
        if (_savingAudit) return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);

        // Registro de actividad en dos guardados: los registros nuevos no tienen Id hasta guardarse. No se envuelven en
        // una transacción porque la estrategia de reintentos de MySQL no admite transacciones manuales; a cambio, cada
        // guardado se reintenta solo ante fallos transitorios. Si el del registro falla, el cambio del usuario ya está
        // hecho: no se le muestra un error por ello y esas entradas se descartan (si se quedaran pendientes, un fallo
        // permanente bloquearía todos los guardados siguientes).
        var pending = AuditTrail.Capture(ChangeTracker, OwnerOfAccount);
        var count = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        if (pending.Count == 0) return count;

        AuditLog.AddRange(AuditTrail.Build(pending, DateTime.UtcNow, automatic: CurrentUserId is null));
        try { _savingAudit = true; await base.SaveChangesAsync(true, cancellationToken); }
        catch (DbUpdateException) { DiscardPendingAudit(); }
        finally { _savingAudit = false; }
        return count;
    }

    /// <summary>Quita del contexto las entradas de actividad que no se han podido guardar.</summary>
    private void DiscardPendingAudit()
    {
        foreach (var e in ChangeTracker.Entries<AuditEntry>().Where(e => e.State == EntityState.Added).ToList())
            e.State = EntityState.Detached;
    }

    /// <summary>
    /// Propietario de una cuenta, para auditar los movimientos (que no guardan el usuario). Con sesión es siempre el
    /// usuario actual, porque los filtros no le dejan tocar cuentas ajenas; sin sesión (procesos automáticos) se busca.
    /// </summary>
    private string? OwnerOfAccount(int accountId) =>
        CurrentUserId ?? Accounts.Local.FirstOrDefault(a => a.Id == accountId)?.UserId
            ?? Accounts.IgnoreQueryFilters().AsNoTracking().Where(a => a.Id == accountId).Select(a => a.UserId).FirstOrDefault();

    /// <summary>
    /// Asigna el usuario actual como propietario de las entidades nuevas que no lo tengan, e impide cambiar el
    /// propietario de las existentes.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// Si se inserta una entidad sin propietario y no hay usuario autenticado, o si se intenta cambiar el propietario.
    /// </exception>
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
