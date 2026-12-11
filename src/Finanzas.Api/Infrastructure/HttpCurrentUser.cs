using System.Security.Claims;
using Finanzas.Infrastructure;

namespace Finanzas.Api.Infrastructure;

/// <summary>Obtiene el usuario autenticado de la petición HTTP actual.</summary>
public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public string? UserId => accessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
}
