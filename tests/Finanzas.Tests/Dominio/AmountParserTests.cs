using Finanzas.Domain.Import;

namespace Finanzas.Tests;

/// <summary>Lectura de importes tal como los escriben los bancos en sus CSV.</summary>
public class AmountParserTests
{
    [Theory]
    [InlineData("-54,30", -54.30)]       // formato español
    [InlineData("1.234,56", 1234.56)]    // miles con punto
    [InlineData("1,234.56", 1234.56)]    // formato inglés
    [InlineData("-1234.5", -1234.5)]
    [InlineData("1.234", 1234)]          // tres cifras tras el separador = separador de miles
    [InlineData("(25,00)", -25)]         // contabilidad: paréntesis = negativo
    [InlineData("25,00-", -25)]          // signo al final
    [InlineData("+450,00 €", 450)]
    [InlineData("12 345,67 EUR", 12345.67)]
    [InlineData("0", 0)]
    public void Parses_common_bank_formats(string text, decimal expected)
    {
        Assert.True(AmountParser.TryParse(text, out var value));
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("12a,00")]
    [InlineData("-")]
    public void Rejects_text_that_is_not_an_amount(string? text) =>
        Assert.False(AmountParser.TryParse(text, out _));
}
