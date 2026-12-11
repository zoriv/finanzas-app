using System.Globalization;

namespace Finanzas.Domain.Import;

/// <summary>
/// Convierte el CSV de un extracto bancario en filas listas para importar.
/// </summary>
/// <remarks>
/// <para>Detección automática (si no se indica en <see cref="CsvImportOptions"/>):</para>
/// <list type="bullet">
///   <item>Separador: el más frecuente en la primera línea (<see cref="CsvLineSplitter.DetectDelimiter"/>).</item>
///   <item>Columnas: por el nombre en la cabecera (fecha, concepto, importe… en español o inglés).</item>
///   <item>Fecha: se prueban los formatos de <see cref="CommonDateFormats"/>.</item>
///   <item>Importe: formato español o internacional (<see cref="AmountParser"/>).</item>
/// </list>
/// Las líneas con errores no detienen la importación: se informan en <see cref="CsvParseResult.Errors"/>.
/// </remarks>
public static class BankCsvParser
{
    /// <summary>Número máximo de filas por archivo, para limitar memoria y tiempo de proceso.</summary>
    public const int MaxRows = 5000;

    /// <summary>Formatos de fecha que se prueban cuando no se indica uno.</summary>
    public static readonly string[] CommonDateFormats =
        ["dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy", "dd.MM.yyyy", "yyyy-MM-dd", "dd/MM/yy", "yyyy/MM/dd"];

    // Palabras que identifican cada columna en la cabecera (comparadas ya normalizadas).
    private static readonly string[] DateHeaders = ["fecha", "fecha operacion", "fecha valor", "f. valor", "f. operacion", "date"];
    private static readonly string[] DescriptionHeaders = ["concepto", "descripcion", "detalle", "movimiento", "description", "concept"];
    private static readonly string[] AmountHeaders = ["importe", "cantidad", "importe (eur)", "importe eur", "amount", "valor"];

    /// <summary>Analiza el contenido completo de un CSV.</summary>
    /// <exception cref="FormatException">Si no se pueden determinar las columnas de fecha, descripción e importe.</exception>
    public static CsvParseResult Parse(string content, CsvImportOptions? options = null)
    {
        options ??= new CsvImportOptions();
        content = content.TrimStart('﻿'); // marca BOM de UTF-8 que añaden Excel y algunos bancos
        var delimiter = options.Delimiter ?? CsvLineSplitter.DetectDelimiter(content);
        var records = CsvLineSplitter.ReadRecords(content, delimiter).ToList();

        var columns = ResolveColumns(records.FirstOrDefault().Fields ?? [], options);
        var rows = new List<ImportedRow>();
        var errors = new List<string>();

        foreach (var (line, fields) in records.Skip(options.HasHeader ? 1 : 0))
        {
            if (rows.Count >= MaxRows)
            {
                errors.Add($"Se han importado las primeras {MaxRows} filas; el resto se ha ignorado.");
                break;
            }

            if (fields.Length <= Math.Max(columns.Date, Math.Max(columns.Description, columns.Amount)))
            {
                errors.Add($"Línea {line}: faltan columnas.");
                continue;
            }
            if (!TryParseDate(fields[columns.Date], options.DateFormat, out var date))
            {
                errors.Add($"Línea {line}: fecha no válida «{Truncate(fields[columns.Date], 30)}».");
                continue;
            }
            if (!AmountParser.TryParse(fields[columns.Amount], out var amount))
            {
                errors.Add($"Línea {line}: importe no válido «{Truncate(fields[columns.Amount], 30)}».");
                continue;
            }
            if (amount == 0)
            {
                errors.Add($"Línea {line}: importe cero, se omite.");
                continue;
            }

            var description = Truncate(fields[columns.Description].Trim(), 200);
            rows.Add(new ImportedRow(line, date, description, Math.Round(amount, 2)));
        }

        return new CsvParseResult(rows, errors, delimiter, columns);
    }

    /// <summary>Intenta leer una fecha con el formato indicado o con los formatos habituales.</summary>
    public static bool TryParseDate(string text, string? format, out DateOnly date)
    {
        var formats = string.IsNullOrWhiteSpace(format) ? CommonDateFormats : [format];
        return DateOnly.TryParseExact(text.Trim(), formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }

    /// <summary>
    /// Columnas indicadas en las opciones o, si faltan, las encontradas por nombre en la cabecera.
    /// Sin cabecera ni opciones se asume el orden fecha, descripción, importe (columnas 0, 1 y 2).
    /// </summary>
    private static DetectedColumns ResolveColumns(string[] header, CsvImportOptions o)
    {
        var normalized = header.Select(TextNormalizer.Normalize).ToArray();
        int Find(string[] names) => o.HasHeader ? Array.FindIndex(normalized, h => names.Contains(h)) : -1;

        var date = o.DateColumn ?? Find(DateHeaders);
        var description = o.DescriptionColumn ?? Find(DescriptionHeaders);
        var amount = o.AmountColumn ?? Find(AmountHeaders);

        if (!o.HasHeader)
        {
            date = o.DateColumn ?? 0;
            description = o.DescriptionColumn ?? 1;
            amount = o.AmountColumn ?? 2;
        }

        if (date < 0 || description < 0 || amount < 0)
        {
            var missing = new[] { (date, "fecha"), (description, "concepto"), (amount, "importe") }
                .Where(x => x.Item1 < 0).Select(x => x.Item2);
            throw new FormatException(
                $"No se encontraron las columnas: {string.Join(", ", missing)}. " +
                "Revisa la cabecera del archivo o indica los números de columna.");
        }
        return new DetectedColumns(date, description, amount);
    }

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max];
}
