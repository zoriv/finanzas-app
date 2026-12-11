using Finanzas.Domain;
using Finanzas.Domain.Import;
using Microsoft.EntityFrameworkCore;

namespace Finanzas.Infrastructure.Services;

/// <summary>Fila de la vista previa de una importación, con la categoría sugerida y el aviso de duplicado.</summary>
public record ImportPreviewRow(int Line, DateOnly Date, string Description, decimal Amount, TransactionType Type,
    int? SuggestedCategoryId, bool Duplicate);

/// <summary>Resultado de la vista previa.</summary>
public record ImportPreview(IReadOnlyList<ImportPreviewRow> Rows, IReadOnlyList<string> Errors, DetectedColumns Columns, char Delimiter);

/// <summary>Fila que el usuario confirma para importar (puede haber cambiado la categoría).</summary>
public record ImportConfirmRow(DateOnly Date, string Description, decimal Amount, int? CategoryId);

/// <summary>Resultado de la importación definitiva.</summary>
public record ImportResult(int Created, int SkippedDuplicates);

/// <summary>Importación de extractos bancarios en dos pasos: vista previa y confirmación.</summary>
/// <remarks>
/// La vista previa no guarda nada: analiza el CSV, sugiere categorías con las reglas y marca los duplicados.
/// La confirmación vuelve a comprobar los duplicados antes de guardar, por si el usuario importó
/// el mismo archivo en otra pestaña mientras tanto.
/// </remarks>
public sealed class TransactionImportService(FinanzasDbContext db, CategorizationService categorization)
{
    /// <summary>Tamaño máximo del CSV, en caracteres (unos 2 MB).</summary>
    public const int MaxContentLength = 2_000_000;

    /// <summary>Analiza el CSV para la cuenta indicada sin guardar nada.</summary>
    /// <exception cref="FormatException">Si no se encuentran las columnas necesarias.</exception>
    public async Task<ImportPreview> PreviewAsync(int accountId, string content, CsvImportOptions options, CancellationToken ct = default)
    {
        var parsed = BankCsvParser.Parse(content, options);
        var detector = await DetectorForAsync(accountId, parsed.Rows, ct);

        var rows = new List<ImportPreviewRow>(parsed.Rows.Count);
        foreach (var r in parsed.Rows)
        {
            var duplicate = detector.IsDuplicateAndRemember(r.Date, r.Type, r.AbsoluteAmount, r.Description);
            rows.Add(new ImportPreviewRow(r.Line, r.Date, r.Description, r.Amount, r.Type,
                await categorization.SuggestAsync(r.Description, r.Type, ct), duplicate));
        }
        return new ImportPreview(rows, parsed.Errors, parsed.Columns, parsed.Delimiter);
    }

    /// <summary>Guarda las filas confirmadas como movimientos de la cuenta, omitiendo los duplicados.</summary>
    /// <param name="accountId">Cuenta del usuario (ya comprobada por quien llama).</param>
    /// <param name="rows">Filas a importar; importe con signo (negativo = gasto).</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <remarks>
    /// Si una fila trae una categoría de tipo distinto al del movimiento (p. ej. una categoría de gasto en un
    /// ingreso), se importa sin categoría en lugar de rechazar todo el lote.
    /// </remarks>
    public async Task<ImportResult> ConfirmAsync(int accountId, IReadOnlyList<ImportConfirmRow> rows, CancellationToken ct = default)
    {
        var categories = await db.Categories.AsNoTracking().ToDictionaryAsync(c => c.Id, ct);
        var detector = await DetectorForAsync(accountId, rows.Select(r => r.Date), ct);

        int created = 0, skipped = 0;
        foreach (var r in rows.Where(r => r.Amount != 0))
        {
            var type = r.Amount < 0 ? TransactionType.Gasto : TransactionType.Ingreso;
            var amount = Math.Round(Math.Abs(r.Amount), 2);
            var description = (r.Description ?? "").Trim();
            if (description.Length > 200) description = description[..200];

            if (detector.IsDuplicateAndRemember(r.Date, type, amount, description)) { skipped++; continue; }

            var expectedKind = type == TransactionType.Ingreso ? CategoryKind.Ingreso : CategoryKind.Gasto;
            int? categoryId = r.CategoryId is int id && categories.TryGetValue(id, out var c) && c.Kind == expectedKind ? id : null;

            db.Transactions.Add(new Transaction
            {
                AccountId = accountId, Type = type, Amount = amount, Date = r.Date,
                Description = description, CategoryId = categoryId
            });
            created++;
        }

        await db.SaveChangesAsync(ct);
        return new ImportResult(created, skipped);
    }

    /// <summary>Detector cargado solo con los movimientos de la cuenta en el rango de fechas del archivo.</summary>
    private Task<DuplicateDetector> DetectorForAsync(int accountId, IEnumerable<ImportedRow> rows, CancellationToken ct) =>
        DetectorForAsync(accountId, rows.Select(r => r.Date), ct);

    private async Task<DuplicateDetector> DetectorForAsync(int accountId, IEnumerable<DateOnly> dates, CancellationToken ct)
    {
        var list = dates.ToList();
        if (list.Count == 0) return new DuplicateDetector([]);
        var (min, max) = (list.Min(), list.Max());
        var existing = await db.Transactions.AsNoTracking()
            .Where(t => t.AccountId == accountId && t.Date >= min && t.Date <= max)
            .ToListAsync(ct);
        return new DuplicateDetector(existing);
    }
}
