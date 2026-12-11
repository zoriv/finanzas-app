namespace Finanzas.Domain;

/// <summary>Ingresos y gastos de un mes. Las transferencias no se incluyen.</summary>
public record MonthlySummary(int Year, int Month, decimal Income, decimal Expenses)
{
    /// <summary>Ahorro del mes: ingresos menos gastos. Puede ser negativo.</summary>
    public decimal Net => Income - Expenses;

    /// <summary>
    /// Tasa de ahorro (ahorro / ingresos), con 4 decimales: 0,25 = 25 %.
    /// Vale 0 si no hubo ingresos, para evitar dividir entre cero.
    /// </summary>
    public decimal SavingsRate => Income == 0 ? 0 : Math.Round(Net / Income, 4);
}
