using Finanzas.Domain.Import;
using Finanzas.Infrastructure;
using Finanzas.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using static Finanzas.Api.Endpoints.EndpointHelpers;

namespace Finanzas.Api.Endpoints;

/// <summary>Importación de extractos bancarios en CSV: <c>/api/import</c>.</summary>
/// <remarks>Formato y ejemplos: <c>docs/IMPORTAR_CSV.md</c>.</remarks>
public static class ImportEndpoints
{
    public static RouteGroupBuilder MapImport(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/import").WithTags("Importación");

        g.MapPost("/preview", async (ImportPreviewRequest req, FinanzasDbContext db, TransactionImportService import) =>
        {
            if (await CheckAccount(req.AccountId, db) is { } error) return error;
            if (string.IsNullOrWhiteSpace(req.Content)) return Invalid("El archivo está vacío.");
            if (req.Content.Length > TransactionImportService.MaxContentLength) return Invalid("El archivo supera el tamaño máximo (2 MB).");

            try
            {
                return Results.Ok(await import.PreviewAsync(req.AccountId, req.Content, req.Options ?? new CsvImportOptions()));
            }
            catch (FormatException ex)
            {
                // Mensaje pensado para el usuario: indica qué columnas faltan.
                return Invalid(ex.Message);
            }
        }).WithSummary("Analiza un CSV sin guardar nada: filas, errores, duplicados y categorías sugeridas");

        g.MapPost("/confirm", async (ImportConfirmRequest req, FinanzasDbContext db, TransactionImportService import) =>
        {
            if (await CheckAccount(req.AccountId, db) is { } error) return error;
            if (req.Rows is null || req.Rows.Count == 0) return Invalid("No hay filas que importar.");
            if (req.Rows.Count > BankCsvParser.MaxRows) return Invalid($"Máximo {BankCsvParser.MaxRows} filas por importación.");
            if (req.Rows.Any(r => r.Date.Year is < 1900 or > 2200 || Math.Abs(r.Amount) > 1_000_000_000m))
                return Invalid("Hay filas con fecha o importe fuera de rango.");

            return Results.Ok(await import.ConfirmAsync(req.AccountId, req.Rows));
        }).WithSummary("Importa las filas confirmadas, omitiendo duplicados");

        return api;
    }

    /// <summary>La cuenta debe existir, ser del usuario (filtro global) y no estar archivada.</summary>
    private static async Task<IResult?> CheckAccount(int accountId, FinanzasDbContext db)
    {
        var account = await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == accountId);
        if (account is null) return Invalid("La cuenta no existe.");
        if (account.Archived) return Invalid("No se puede importar en una cuenta archivada.");
        return null;
    }
}
