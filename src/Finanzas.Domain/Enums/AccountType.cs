namespace Finanzas.Domain;

/// <summary>
/// Tipo de cuenta. Solo es informativo (icono y etiqueta en la interfaz):
/// el cálculo del saldo es igual para todos los tipos.
/// </summary>
/// <remarks>Se guarda como texto en la base de datos, así que renombrar un valor exige una migración de datos.</remarks>
public enum AccountType
{
    /// <summary>Cuenta corriente o de nómina.</summary>
    Corriente,

    /// <summary>Cuenta de ahorro o depósito.</summary>
    Ahorro,

    /// <summary>Dinero en efectivo (cartera, hucha).</summary>
    Efectivo,

    /// <summary>Tarjeta de crédito. Su saldo suele ser negativo hasta que se liquida.</summary>
    TarjetaCredito,

    /// <summary>Cuenta de valores, fondos o similar.</summary>
    Inversion
}
