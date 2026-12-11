using System.Security.Claims;
using Finanzas.Infrastructure;
using Microsoft.AspNetCore.Identity;
using static Finanzas.Api.Endpoints.EndpointHelpers;

namespace Finanzas.Api.Endpoints;

/// <summary>Sesión y alta inicial del usuario.</summary>
public static class UserEndpoints
{
    /// <summary>Endpoints de sesión que complementan a los de Identity (/api/auth/register, /login…).</summary>
    public static RouteGroupBuilder MapUserEndpoints(this RouteGroupBuilder auth, RouteGroupBuilder api)
    {
        auth.MapPost("/logout", async (SignInManager<IdentityUser> signIn) =>
        {
            await signIn.SignOutAsync();
            return Results.NoContent();
        }).RequireAuthorization();

        api.MapGet("/me", (ClaimsPrincipal user) =>
            Results.Ok(new { email = user.FindFirstValue(ClaimTypes.Email) ?? user.Identity?.Name }))
            .WithTags("Usuario");

        // Se llama tras el registro: crea categorías por defecto y, si se pide, datos de ejemplo.
        api.MapPost("/onboarding", (OnboardingInput input, FinanzasDbContext db) =>
        {
            DemoDataSeeder.EnsureDefaultCategories(db);
            var seeded = input.DemoData && DemoDataSeeder.Seed(db, Today);
            return Results.Ok(new { demoData = seeded });
        }).WithTags("Usuario");

        return auth;
    }
}
