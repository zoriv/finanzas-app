using System.Text;

namespace Finanzas.Domain.Import;

/// <summary>Divide texto CSV en registros y campos según RFC 4180.</summary>
/// <remarks>
/// Admite campos entre comillas con el separador o saltos de línea dentro, y comillas escapadas
/// duplicándolas (<c>""</c>). No depende de ninguna librería externa.
/// </remarks>
public static class CsvLineSplitter
{
    /// <summary>Lee todos los registros del texto. Ignora los registros completamente vacíos.</summary>
    /// <returns>Pares (número de línea donde empieza el registro, campos).</returns>
    public static IEnumerable<(int Line, string[] Fields)> ReadRecords(string content, char delimiter)
    {
        var fields = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;
        var line = 1;
        var recordStartLine = 1;

        for (var i = 0; i < content.Length; i++)
        {
            var c = content[i];

            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < content.Length && content[i + 1] == '"') { field.Append('"'); i++; } // comilla escapada
                    else inQuotes = false;
                }
                else
                {
                    if (c == '\n') line++;
                    field.Append(c);
                }
                continue;
            }

            if (c == '"' && field.Length == 0) inQuotes = true;
            else if (c == delimiter) { fields.Add(field.ToString()); field.Clear(); }
            else if (c == '\r') { /* se trata junto con \n */ }
            else if (c == '\n')
            {
                fields.Add(field.ToString()); field.Clear();
                if (fields.Any(f => f.Length > 0)) yield return (recordStartLine, fields.ToArray());
                fields.Clear();
                line++;
                recordStartLine = line;
            }
            else field.Append(c);
        }

        // Último registro sin salto de línea final.
        fields.Add(field.ToString());
        if (fields.Any(f => f.Length > 0)) yield return (recordStartLine, fields.ToArray());
    }

    /// <summary>
    /// Adivina el separador contando <c>;</c>, <c>,</c> y tabuladores fuera de comillas en la primera línea.
    /// En caso de empate gana <c>;</c>, el más habitual en bancos españoles, porque la coma suele ser decimal.
    /// </summary>
    public static char DetectDelimiter(string content)
    {
        var firstLine = content.Split('\n', 2)[0];
        int semicolons = 0, commas = 0, tabs = 0;
        var inQuotes = false;
        foreach (var c in firstLine)
        {
            if (c == '"') inQuotes = !inQuotes;
            else if (!inQuotes)
            {
                if (c == ';') semicolons++;
                else if (c == ',') commas++;
                else if (c == '\t') tabs++;
            }
        }
        if (tabs > semicolons && tabs > commas) return '\t';
        return commas > semicolons ? ',' : ';';
    }
}
