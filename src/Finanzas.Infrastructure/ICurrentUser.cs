namespace Finanzas.Infrastructure;

/// <summary>Usuario autenticado de la petición actual (null fuera de una petición o sin sesión).</summary>
public interface ICurrentUser
{
    string? UserId { get; }
}

/// <summary>Implementación fija, útil en tests, herramientas y tareas en segundo plano.</summary>
public sealed class FixedCurrentUser(string? userId) : ICurrentUser
{
    public string? UserId { get; } = userId;
}
