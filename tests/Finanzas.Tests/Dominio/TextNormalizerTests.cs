using Finanzas.Domain;

namespace Finanzas.Tests;

/// <summary>Normalización de textos para comparar descripciones.</summary>
public class TextNormalizerTests
{
    [Theory]
    [InlineData("  Café   CON   Leche ", "cafe con leche")]
    [InlineData("ÁÉÍÓÚ àèìòù Üü", "aeiou aeiou uu")]
    [InlineData("Peña Año", "peña año")] // la ñ es una letra distinta en español y se conserva
    [InlineData("línea1\tlínea2\nfin", "linea1 linea2 fin")]
    [InlineData(null, "")]
    [InlineData("", "")]
    public void Normalizes_case_accents_and_whitespace(string? input, string expected) =>
        Assert.Equal(expected, TextNormalizer.Normalize(input));
}
