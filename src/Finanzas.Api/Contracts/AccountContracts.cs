using Finanzas.Domain;

namespace Finanzas.Api;

/// <summary>Datos para crear o editar una cuenta.</summary>
/// <param name="Name">Nombre visible (obligatorio, máx. 80).</param>
/// <param name="Type">Tipo de cuenta.</param>
/// <param name="Currency">Código ISO de 3 letras; si falta, EUR.</param>
/// <param name="InitialBalance">Saldo previo al primer movimiento.</param>
/// <param name="Archived">Solo al editar: archiva o reactiva la cuenta.</param>
public record AccountInput(string Name, AccountType Type, string? Currency, decimal InitialBalance, bool Archived = false);

/// <summary>Cuenta tal como la ve la interfaz, con el saldo actual ya calculado.</summary>
/// <param name="LastUsed">Fecha del último movimiento de la cuenta, o null si no tiene.</param>
public record AccountView(int Id, string Name, AccountType Type, string Currency, decimal InitialBalance, decimal Balance, bool Archived,
    DateOnly? LastUsed);
