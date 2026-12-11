using System.Globalization;
using System.Text;

namespace Finanzas.Domain;

/// <summary>Normalización de textos para compararlos sin tener en cuenta la forma de escribirlos.</summary>
public static class TextNormalizer
{
    /// <summary>
    /// Pasa a minúsculas, quita tildes y diéresis (pero conserva la ñ), elimina espacios al inicio y al final
    /// y reduce los espacios repetidos a uno.
    /// </summary>
    /// <example><c>"  CAFÉ   Peñalara "</c> → <c>"cafe peñalara"</c></example>
    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";

        // La ñ se protege antes de descomponer: en forma NFD sería "n" + tilde y se perdería.
        var protectedText = text.Trim().ToLowerInvariant().Replace('ñ', '\u0001');
        var decomposed = protectedText.Normalize(NormalizationForm.FormD);

        var sb = new StringBuilder(decomposed.Length);
        var previousWasSpace = false;
        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue; // tildes
            if (char.IsWhiteSpace(ch))
            {
                if (!previousWasSpace) sb.Append(' ');
                previousWasSpace = true;
                continue;
            }
            sb.Append(ch == '\u0001' ? 'ñ' : ch);
            previousWasSpace = false;
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}
