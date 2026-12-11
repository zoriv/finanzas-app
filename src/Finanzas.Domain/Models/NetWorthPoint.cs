namespace Finanzas.Domain;

/// <summary>Patrimonio neto (suma de saldos de las cuentas no archivadas) al cierre de un mes.</summary>
public record NetWorthPoint(int Year, int Month, decimal Value);
