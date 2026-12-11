using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using Finanzas.Infrastructure.Services;
using Microsoft.AspNetCore.Identity;
using static Finanzas.Api.Endpoints.EndpointHelpers;

namespace Finanzas.Api.Endpoints;

/// <summary>Derechos del RGPD sobre los propios datos: <c>/api/privacy</c>.</summary>
public static class PrivacyEndpoints
{
    private static readonly JsonSerializerOptions ExportJson = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static RouteGroupBuilder MapPrivacy(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/privacy").WithTags("Privacidad");

        // Derecho de acceso y portabilidad (arts. 15 y 20 RGPD): todos los datos en un JSON descargable.
        g.MapGet("/export", async (ClaimsPrincipal user, UserDataExporter exporter) =>
        {
            var data = await exporter.ExportAsync(user.FindFirstValue(ClaimTypes.Email) ?? user.Identity?.Name);
            var bytes = JsonSerializer.SerializeToUtf8Bytes(data, ExportJson);
            return Results.File(bytes, "application/json", $"finanzas-mis-datos-{DateTime.UtcNow:yyyyMMdd}.json");
        }).WithSummary("Descarga todos los datos del usuario en JSON");

        // Derecho de supresión (art. 17 RGPD). Se pide la contraseña para evitar borrados desde una sesión robada
        // o un descuido. El borrado del usuario arrastra todos sus datos por las claves foráneas en cascada.
        g.MapPost("/delete-account", async (DeleteAccountRequest req, ClaimsPrincipal principal,
            UserManager<IdentityUser> users, SignInManager<IdentityUser> signIn, ILogger<DeleteAccountRequest> logger) =>
        {
            var user = await users.GetUserAsync(principal);
            if (user is null) return Results.Unauthorized();
            if (string.IsNullOrEmpty(req.Password) || !await users.CheckPasswordAsync(user, req.Password))
                return Invalid("La contraseña no es correcta.");

            var result = await users.DeleteAsync(user);
            if (!result.Succeeded) return Invalid([.. result.Errors.Select(e => e.Description)]);

            await signIn.SignOutAsync();
            // Solo el id, nunca el email: los logs no deben contener datos personales.
            logger.LogInformation("Cuenta {UserId} eliminada a petición del usuario.", user.Id);
            return Results.NoContent();
        }).WithSummary("Borra la cuenta y todos sus datos (exige la contraseña)");

        return api;
    }
}
