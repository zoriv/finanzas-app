using Finanzas.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Finanzas.Infrastructure.Persistence.Configurations;

/// <summary>Configuración común a todas las entidades que pertenecen a un usuario.</summary>
internal static class OwnershipExtensions
{
    /// <summary>
    /// Columna <c>UserId</c> obligatoria e indexada, con clave foránea a <c>AspNetUsers</c> y borrado en cascada:
    /// al eliminar un usuario se eliminan todos sus datos (derecho de supresión del RGPD).
    /// </summary>
    /// <remarks>
    /// La longitud 255 coincide con la de <c>AspNetUsers.Id</c> en MySQL; si difiriera, la clave foránea fallaría.
    /// El filtro por usuario NO se configura aquí, sino en <see cref="FinanzasDbContext"/>, porque necesita
    /// referenciar la instancia del contexto para que EF Core lo evalúe en cada consulta.
    /// </remarks>
    public static EntityTypeBuilder<T> OwnedByUser<T>(this EntityTypeBuilder<T> e) where T : class, IUserOwned
    {
        e.Property(x => x.UserId).HasMaxLength(255).IsRequired();
        e.HasIndex(x => x.UserId);
        e.HasOne<IdentityUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        return e;
    }
}
