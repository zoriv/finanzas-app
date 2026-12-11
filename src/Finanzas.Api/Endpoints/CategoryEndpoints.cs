using System.Text.RegularExpressions;
using Finanzas.Domain;
using Finanzas.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Finanzas.Api.Endpoints.EndpointHelpers;

namespace Finanzas.Api.Endpoints;

/// <summary>Categorías de ingreso y gasto: <c>/api/categories</c>.</summary>
/// <remarks>
/// <list type="bullet">
/// <item><c>GET /</c>: categorías ordenadas por tipo y nombre.</item>
/// <item><c>POST /</c>: crea una categoría (nombre único por tipo, color <c>#RRGGBB</c>).</item>
/// <item><c>DELETE /{id}</c>: borra la categoría; sus movimientos quedan sin categoría y se borran sus presupuestos y reglas.</item>
/// </list>
/// </remarks>
public static partial class CategoryEndpoints
{
    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex HexColor();

    public static RouteGroupBuilder MapCategories(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/categories").WithTags("Categorías");

        g.MapGet("/", async (FinanzasDbContext db) =>
            (await db.Categories.AsNoTracking().ToListAsync()).OrderBy(c => c.Kind).ThenBy(c => c.Name));

        g.MapPost("/", async (CategoryInput input, FinanzasDbContext db) =>
        {
            if (string.IsNullOrWhiteSpace(input.Name)) return Invalid("El nombre es obligatorio.");
            var name = input.Name.Trim();
            if (name.Length > 60) return Invalid("El nombre no puede superar 60 caracteres.");
            var color = string.IsNullOrWhiteSpace(input.Color) ? "#2f5fe3" : input.Color.Trim();
            if (!HexColor().IsMatch(color)) return Invalid("El color debe tener el formato #RRGGBB.");
            if (await db.Categories.AnyAsync(c => c.Name == name && c.Kind == input.Kind)) return Invalid("Ya existe esa categoría.");

            var c = new Category { Name = name, Kind = input.Kind, Color = color };
            db.Categories.Add(c);
            await db.SaveChangesAsync();
            return Results.Created($"/api/categories/{c.Id}", c);
        });

        g.MapDelete("/{id:int}", async (int id, FinanzasDbContext db) =>
        {
            var c = await db.Categories.FirstOrDefaultAsync(x => x.Id == id);
            if (c is null) return Results.NotFound();
            db.Categories.Remove(c);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        return api;
    }
}
