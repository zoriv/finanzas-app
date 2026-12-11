namespace Finanzas.Domain.Import;

/// <summary>Resultado de analizar un extracto: filas válidas, errores por línea y columnas detectadas.</summary>
/// <param name="Rows">Filas válidas, en el orden del archivo.</param>
/// <param name="Errors">Mensajes del tipo "Línea 7: fecha no válida". Una fila con error no aparece en <paramref name="Rows"/>.</param>
/// <param name="Delimiter">Separador usado (detectado o indicado).</param>
/// <param name="Columns">Índices de columna usados para fecha, descripción e importe.</param>
public record CsvParseResult(
    IReadOnlyList<ImportedRow> Rows,
    IReadOnlyList<string> Errors,
    char Delimiter,
    DetectedColumns Columns);

/// <summary>Índices (desde 0) de las columnas usadas en la importación.</summary>
public record DetectedColumns(int Date, int Description, int Amount);
