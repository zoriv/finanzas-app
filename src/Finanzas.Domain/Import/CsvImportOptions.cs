namespace Finanzas.Domain.Import;

/// <summary>Cómo interpretar un extracto bancario en CSV.</summary>
/// <remarks>
/// Todos los campos son opcionales. Lo que no se indique se detecta automáticamente
/// (ver <see cref="BankCsvParser"/>).
/// </remarks>
public record CsvImportOptions
{
    /// <summary>Separador de campos (<c>;</c>, <c>,</c> o tabulador). Null = detectar con la primera línea.</summary>
    public char? Delimiter { get; init; }

    /// <summary>Si la primera línea contiene nombres de columna. Por defecto, sí.</summary>
    public bool HasHeader { get; init; } = true;

    /// <summary>Índice (desde 0) de la columna de fecha. Null = buscar por nombre en la cabecera.</summary>
    public int? DateColumn { get; init; }

    /// <summary>Índice de la columna de descripción o concepto.</summary>
    public int? DescriptionColumn { get; init; }

    /// <summary>Índice de la columna de importe con signo (negativo = gasto).</summary>
    public int? AmountColumn { get; init; }

    /// <summary>
    /// Formato de fecha (.NET), p. ej. <c>dd/MM/yyyy</c>. Null = probar los formatos más comunes en bancos
    /// españoles (<see cref="BankCsvParser.CommonDateFormats"/>).
    /// </summary>
    public string? DateFormat { get; init; }
}
