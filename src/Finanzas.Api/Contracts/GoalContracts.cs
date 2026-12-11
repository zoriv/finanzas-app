namespace Finanzas.Api;

/// <summary>Datos para crear una meta de ahorro.</summary>
public record GoalInput(string Name, decimal TargetAmount, decimal CurrentAmount, DateOnly? Deadline);

/// <summary>Meta de ahorro con su progreso calculado.</summary>
/// <param name="Progress">Fracción completada, de 0 a 1.</param>
/// <param name="MonthlyNeeded">Ahorro mensual necesario para llegar a la fecha límite; null si no tiene fecha.</param>
public record GoalView(int Id, string Name, decimal TargetAmount, decimal CurrentAmount, DateOnly? Deadline,
    decimal Progress, bool Completed, decimal? MonthlyNeeded);

/// <summary>Aportación (importe positivo) o retirada (negativo) de una meta.</summary>
public record ContributionInput(decimal Amount);
