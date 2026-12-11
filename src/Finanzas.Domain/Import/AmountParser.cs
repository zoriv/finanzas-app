using System.Globalization;

namespace Finanzas.Domain.Import;

/// <summary>Interpreta importes escritos con formato español o internacional.</summary>
public static class AmountParser
{
    /// <summary>
    /// Convierte un texto en importe con signo. Detecta el separador decimal por su posición:
    /// el último <c>,</c> o <c>.</c> seguido de 1 o 2 dígitos al final se considera decimal,
    /// y el resto, separador de miles.
    /// </summary>
    /// <example>
    /// <c>"1.234,56"</c> → 1234.56 · <c>"-12,3"</c> → -12.30 · <c>"1,234.56"</c> → 1234.56 ·
    /// <c>"(45,00)"</c> → -45.00 · <c>"1.234"</c> → 1234 · <c>"-30 €"</c> → -30
    /// </example>
    /// <returns>False si el texto no contiene un número válido.</returns>
    public static bool TryParse(string? text, out decimal amount)
    {
        amount = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;

        var s = text.Trim()
            .Replace("€", "").Replace("EUR", "", StringComparison.OrdinalIgnoreCase)
            .Replace(" ", "").Replace(" ", "");

        // Formato contable: los negativos van entre paréntesis.
        var negative = false;
        if (s.StartsWith('(') && s.EndsWith(')')) { negative = true; s = s[1..^1]; }
        if (s.StartsWith('-')) { negative = !negative; s = s[1..]; }
        else if (s.StartsWith('+')) s = s[1..];
        if (s.EndsWith('-')) { negative = !negative; s = s[..^1]; } // algunos bancos ponen el signo al final

        if (s.Length == 0 || s.Any(c => !char.IsDigit(c) && c != '.' && c != ',')) return false;

        var lastSep = s.LastIndexOfAny(['.', ',']);
        string integerPart, decimalPart = "";
        if (lastSep >= 0 && s.Length - lastSep - 1 is 1 or 2)
        {
            integerPart = s[..lastSep];
            decimalPart = s[(lastSep + 1)..];
        }
        else integerPart = s;

        integerPart = integerPart.Replace(".", "").Replace(",", "");
        if (integerPart.Length == 0) integerPart = "0";

        if (!decimal.TryParse($"{integerPart}.{(decimalPart.Length == 0 ? "0" : decimalPart)}",
                NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value))
            return false;

        amount = negative ? -value : value;
        return true;
    }
}
