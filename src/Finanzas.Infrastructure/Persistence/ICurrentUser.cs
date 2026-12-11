namespace Finanzas.Infrastructure;

/// <summary>Usuario autenticado en el contexto actual.</summary>
/// <remarks>
/// <see cref="FinanzasDbContext"/> lo usa para filtrar las consultas y asignar propietarios.
/// En la API lo implementa <c>HttpCurrentUser</c>, que lee la cookie de sesión.
/// </remarks>
public interface ICurrentUser
{
    /// <summary>Id del usuario, o null fuera de una petición autenticada (arranque, tareas en segundo plano).</summary>
    string? UserId { get; }
}

/// <summary>Usuario fijo, para tests, herramientas y tareas que actúan en nombre de un usuario concreto.</summary>
public sealed class FixedCurrentUser(string? userId) : ICurrentUser
{
    public string? UserId { get; } = userId;
}
