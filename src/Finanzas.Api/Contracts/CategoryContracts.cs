using Finanzas.Domain;

namespace Finanzas.Api;

/// <summary>Datos para crear una categoría.</summary>
/// <param name="Name">Nombre (obligatorio, máx. 60, único por tipo).</param>
/// <param name="Kind">Ingreso o gasto.</param>
/// <param name="Color">Color <c>#RRGGBB</c>; si falta, azul de la marca.</param>
public record CategoryInput(string Name, CategoryKind Kind, string? Color);
