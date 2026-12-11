namespace Finanzas.Domain;

/// <summary>
/// Entidad que pertenece a un único usuario.
/// </summary>
/// <remarks>
/// La capa de infraestructura se encarga de dos cosas para todas las entidades que implementan esta interfaz:
/// <list type="number">
///   <item>Filtra todas las consultas por el usuario de la sesión (filtro global de EF Core).</item>
///   <item>Rellena <see cref="UserId"/> al insertar e impide cambiarlo después.</item>
/// </list>
/// Por eso el código de la API nunca asigna ni comprueba <see cref="UserId"/> a mano.
/// </remarks>
public interface IUserOwned
{
    /// <summary>Identificador del usuario propietario (clave de la tabla <c>AspNetUsers</c>).</summary>
    string UserId { get; set; }
}
