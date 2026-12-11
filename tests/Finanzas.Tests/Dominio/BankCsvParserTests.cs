using Finanzas.Domain;
using Finanzas.Domain.Import;

namespace Finanzas.Tests;

/// <summary>Lectura de extractos bancarios en CSV.</summary>
public class BankCsvParserTests
{
    [Fact]
    public void Detects_semicolon_delimiter_and_spanish_column_names()
    {
        const string csv = "F. Valor;Concepto;Importe;Saldo\n02/12/2026;MERCADONA;-54,30;1.200,00\n03/12/2026;Nómina;2.450,00;3.650,00\n";
        var r = BankCsvParser.Parse(csv);

        Assert.Equal(';', r.Delimiter);
        Assert.Equal(new DetectedColumns(0, 1, 2), r.Columns);
        Assert.Empty(r.Errors);
        Assert.Equal(2, r.Rows.Count);
        Assert.Equal(new ImportedRow(2, new DateOnly(2026, 12, 2), "MERCADONA", -54.30m), r.Rows[0]);
        Assert.Equal(TransactionType.Ingreso, r.Rows[1].Type);
    }

    [Fact]
    public void Handles_quoted_fields_with_delimiters_and_escaped_quotes()
    {
        const string csv = "Date,Description,Amount\n2026-12-01,\"Tienda \"\"La Esquina\"\", S.L.\",\"-1,234.50\"\n";
        var row = Assert.Single(BankCsvParser.Parse(csv).Rows);
        Assert.Equal("Tienda \"La Esquina\", S.L.", row.Description);
        Assert.Equal(-1234.50m, row.Amount);
    }

    [Fact]
    public void Reports_bad_rows_without_aborting_the_whole_file()
    {
        const string csv = "Fecha;Concepto;Importe\n01/12/2026;Bien;-10,00\nayer;Mal fecha;-5\n02/12/2026;Mal importe;diez\n\n";
        var r = BankCsvParser.Parse(csv);
        Assert.Single(r.Rows);
        Assert.Equal(2, r.Errors.Count);
        Assert.Contains(r.Errors, e => e.Contains("Línea 3"));
    }

    [Fact]
    public void Uses_explicit_columns_and_date_format_when_there_is_no_header()
    {
        var options = new CsvImportOptions { HasHeader = false, Delimiter = ',', DateColumn = 2, DescriptionColumn = 0, AmountColumn = 1, DateFormat = "MM/dd/yyyy" };
        var row = Assert.Single(BankCsvParser.Parse("Cafe,-3.20,12/24/2026\n", options).Rows);
        Assert.Equal(new DateOnly(2026, 12, 24), row.Date);
    }

    [Fact]
    public void Throws_a_readable_error_when_required_columns_are_missing()
    {
        var ex = Assert.Throws<FormatException>(() => BankCsvParser.Parse("Uno;Dos\n1;2\n"));
        Assert.Contains("columna", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("a;b;c\n1;2;3", ';')]
    [InlineData("a,b,c\n1,2,3", ',')]
    [InlineData("a\tb\tc\n1\t2\t3", '\t')]
    [InlineData("\"x;y\",b,c\n1,2,3", ',')] // el ; entre comillas no cuenta
    public void Detects_the_delimiter_from_the_first_line(string content, char expected) =>
        Assert.Equal(expected, CsvLineSplitter.DetectDelimiter(content));
}
