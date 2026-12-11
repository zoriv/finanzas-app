using System.Globalization;
using System.Text;
using Finanzas.Domain.Reports;
using Finanzas.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Finanzas.Api.Endpoints;

/// <summary>Informes: <c>/api/reports</c>.</summary>
public static class ReportEndpoints
{
    private static readonly string[] MonthNames =
        ["Ene", "Feb", "Mar", "Abr", "May", "Jun", "Jul", "Ago", "Sep", "Oct", "Nov", "Dic"];

    public static RouteGroupBuilder MapReports(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/reports").WithTags("Informes");

        g.MapGet("/annual", async (FinanzasDbContext db, int? year) =>
            await BuildAsync(db, NormalizeYear(year)))
            .WithSummary("Informe anual: meses, categorías, mayores gastos y comparación con el año anterior");

        g.MapGet("/annual.csv", async (FinanzasDbContext db, int? year) =>
        {
            var y = NormalizeYear(year);
            var report = await BuildAsync(db, y);
            var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(ToCsv(report))).ToArray();
            return Results.File(bytes, "text/csv; charset=utf-8", $"zoriv-informe-{y}.csv");
        }).WithSummary("Matriz de gasto por categoría y mes en CSV (separador ; y coma decimal)");

        g.MapGet("/years", async (FinanzasDbContext db) =>
        {
            // Años con movimientos, para el selector de la interfaz. Siempre incluye el año actual.
            var years = await db.Transactions.AsNoTracking().Select(t => t.Date.Year).Distinct().ToListAsync();
            years.Add(DateTime.Today.Year);
            return years.Distinct().OrderByDescending(y => y);
        }).WithSummary("Años con movimientos");

        return api;
    }

    private static int NormalizeYear(int? year) => year is >= 2000 and <= 2100 ? year.Value : DateTime.Today.Year;

    /// <summary>Carga los movimientos del año y del anterior (para la comparación) y construye el informe.</summary>
    private static async Task<AnnualReport> BuildAsync(FinanzasDbContext db, int year)
    {
        var from = new DateOnly(year - 1, 1, 1);
        var to = new DateOnly(year, 12, 31);
        var txs = await db.Transactions.AsNoTracking().Where(t => t.Date >= from && t.Date <= to).ToListAsync();
        var categories = await db.Categories.AsNoTracking().ToListAsync();
        return AnnualReportBuilder.Build(year, txs, categories);
    }

    /// <summary>Una fila por categoría con sus 12 meses y el total, y una fila final de totales.</summary>
    private static string ToCsv(AnnualReport r)
    {
        // Separador ";" y coma decimal: es lo que espera Excel configurado en español.
        var inv = CultureInfo.GetCultureInfo("es-ES");
        var sb = new StringBuilder("Categoría;" + string.Join(';', MonthNames) + ";Total\n");
        foreach (var c in r.Categories)
            sb.Append(TransactionEndpoints.Csv(c.Name)).Append(';')
              .Append(string.Join(';', c.Monthly.Select(v => v.ToString("0.00", inv))))
              .Append(';').Append(c.Total.ToString("0.00", inv)).Append('\n');
        sb.Append("Total gastos;").Append(string.Join(';', r.Months.Select(m => m.Expenses.ToString("0.00", inv))))
          .Append(';').Append(r.TotalExpenses.ToString("0.00", inv)).Append('\n');
        sb.Append("Total ingresos;").Append(string.Join(';', r.Months.Select(m => m.Income.ToString("0.00", inv))))
          .Append(';').Append(r.TotalIncome.ToString("0.00", inv)).Append('\n');
        return sb.ToString();
    }
}
