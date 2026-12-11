namespace Finanzas.Domain;

/// <summary>
/// Naturaleza de una categoría. Un movimiento de tipo <see cref="TransactionType.Ingreso"/> solo admite
/// categorías de ingreso, y uno de tipo <see cref="TransactionType.Gasto"/> solo categorías de gasto.
/// </summary>
public enum CategoryKind
{
    /// <summary>Categoría para entradas de dinero (nómina, ventas…).</summary>
    Ingreso,

    /// <summary>Categoría para salidas de dinero (vivienda, comida…). Es la única que admite presupuestos.</summary>
    Gasto
}
