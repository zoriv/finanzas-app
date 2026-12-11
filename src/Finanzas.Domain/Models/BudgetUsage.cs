namespace Finanzas.Domain;

/// <summary>Estado de un presupuesto según el porcentaje gastado.</summary>
public enum BudgetStatus
{
    /// <summary>Gastado menos del 80 % del límite.</summary>
    Ok,

    /// <summary>Gastado entre el 80 % y el 100 % del límite.</summary>
    Aviso,

    /// <summary>Gastado el 100 % del límite o más.</summary>
    Superado
}

/// <summary>Uso de un presupuesto mensual: cuánto se ha gastado frente al límite.</summary>
public record BudgetUsage(int BudgetId, int CategoryId, string CategoryName, decimal Limit, decimal Spent)
{
    /// <summary>Lo que queda por gastar. Negativo si se ha superado el límite.</summary>
    public decimal Remaining => Limit - Spent;

    /// <summary>Fracción gastada con 4 decimales (1,0 = 100 %). Puede ser mayor que 1.</summary>
    public decimal Ratio => Limit == 0 ? 0 : Math.Round(Spent / Limit, 4);

    /// <summary>Umbrales: <see cref="BudgetStatus.Aviso"/> desde el 80 % y <see cref="BudgetStatus.Superado"/> desde el 100 %.</summary>
    public BudgetStatus Status => Ratio >= 1 ? BudgetStatus.Superado : Ratio >= 0.8m ? BudgetStatus.Aviso : BudgetStatus.Ok;
}
