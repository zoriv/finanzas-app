namespace Finanzas.Domain.Import;

/// <summary>Detecta filas importadas que ya existen como movimientos, para no registrarlas dos veces.</summary>
/// <remarks>
/// Dos movimientos se consideran el mismo si coinciden la cuenta, la fecha, el tipo, el importe y la descripción
/// normalizada (sin mayúsculas, tildes ni espacios extra). Sirve para reimportar un extracto que se solapa
/// con otro anterior sin duplicar nada.
/// </remarks>
public sealed class DuplicateDetector
{
    private readonly HashSet<string> _existing;

    /// <param name="existingTransactions">Movimientos ya guardados de la cuenta destino de la importación.</param>
    public DuplicateDetector(IEnumerable<Transaction> existingTransactions)
    {
        _existing = existingTransactions.Select(t => Key(t.Date, t.Type, t.Amount, t.Description)).ToHashSet();
    }

    /// <summary>
    /// Indica si la fila ya existe. Si no existe, la recuerda: así dos filas idénticas dentro del mismo archivo
    /// también se detectan como duplicadas.
    /// </summary>
    public bool IsDuplicateAndRemember(DateOnly date, TransactionType type, decimal absoluteAmount, string description) =>
        !_existing.Add(Key(date, type, absoluteAmount, description));

    /// <summary>Indica si la fila ya existe, sin recordarla.</summary>
    public bool IsDuplicate(DateOnly date, TransactionType type, decimal absoluteAmount, string description) =>
        _existing.Contains(Key(date, type, absoluteAmount, description));

    private static string Key(DateOnly date, TransactionType type, decimal amount, string description) =>
        $"{date:yyyy-MM-dd}|{type}|{Math.Round(amount, 2):0.00}|{TextNormalizer.Normalize(description)}";
}
