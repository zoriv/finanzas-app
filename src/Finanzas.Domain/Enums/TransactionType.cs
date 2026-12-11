namespace Finanzas.Domain;

/// <summary>Tipo de movimiento. Determina el signo con el que el importe afecta a los saldos.</summary>
public enum TransactionType
{
    /// <summary>Entrada de dinero: suma el importe a la cuenta.</summary>
    Ingreso,

    /// <summary>Salida de dinero: resta el importe de la cuenta.</summary>
    Gasto,

    /// <summary>
    /// Traspaso entre dos cuentas propias: resta en la cuenta de origen y suma en la de destino.
    /// No cuenta como ingreso ni como gasto en los resúmenes, porque el patrimonio total no cambia.
    /// </summary>
    Transferencia
}
