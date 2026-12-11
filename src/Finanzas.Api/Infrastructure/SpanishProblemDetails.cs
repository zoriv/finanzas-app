using Microsoft.AspNetCore.Http;

namespace Finanzas.Api.Infrastructure;

/// <summary>
/// Traduce al español los títulos de las respuestas de error (ProblemDetails, RFC 9457).
/// ASP.NET Core los genera en inglés ("Not Found", "One or more validation errors occurred."…)
/// y la interfaz los muestra tal cual cuando no hay un mensaje más concreto.
/// </summary>
public static class SpanishProblemDetails
{
    /// <summary>Título en español por código HTTP.</summary>
    public static readonly IReadOnlyDictionary<int, string> Titles = new Dictionary<int, string>
    {
        [400] = "La petición no es válida.",
        [401] = "Tienes que iniciar sesión.",
        [403] = "No tienes permiso para hacer esto.",
        [404] = "No se ha encontrado el recurso.",
        [405] = "Método no permitido.",
        [409] = "Conflicto: el recurso ha cambiado. Recarga e inténtalo de nuevo.",
        [413] = "La petición es demasiado grande.",
        [415] = "Formato de contenido no admitido.",
        [429] = "Demasiadas peticiones. Espera un momento.",
        [500] = "Error interno del servidor. Inténtalo de nuevo más tarde.",
        [503] = "Servicio no disponible temporalmente.",
    };

    /// <summary>Título de los errores de validación (los que devuelve <c>Results.ValidationProblem</c>).</summary>
    public const string ValidationTitle = "Hay datos que no son válidos.";

    /// <summary>Registra la traducción en <c>AddProblemDetails</c>.</summary>
    public static IServiceCollection AddSpanishProblemDetails(this IServiceCollection services) =>
        services.AddProblemDetails(o => o.CustomizeProblemDetails = ctx =>
        {
            var p = ctx.ProblemDetails;
            if (p is HttpValidationProblemDetails) p.Title = ValidationTitle;
            else if (p.Status is int status && Titles.TryGetValue(status, out var title)) p.Title = title;
            // El enlace "type" apunta a la RFC en inglés y no aporta nada a la interfaz.
            p.Type = null;
        });
}
