namespace Finanzas.Domain.Import;

/// <summary>Una línea válida de un extracto bancario.</summary>
/// <param name="Line">Número de línea en el archivo (desde 1), para mostrar errores y la vista previa.</param>
/// <param name="Date">Fecha del movimiento.</param>
/// <param name="Description">Concepto tal como viene del banco (recortado a 200 caracteres).</param>
/// <param name="Amount">Importe con signo: negativo = gasto, positivo = ingreso. Nunca es cero.</param>
public record ImportedRow(int Line, DateOnly Date, string Description, decimal Amount)
{
    /// <summary>Tipo de movimiento que corresponde al signo del importe.</summary>
    public TransactionType Type => Amount < 0 ? TransactionType.Gasto : TransactionType.Ingreso;

    /// <summary>Importe en valor absoluto, como se guarda en <see cref="Transaction.Amount"/>.</summary>
    public decimal AbsoluteAmount => Math.Abs(Amount);
}
