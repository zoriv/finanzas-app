namespace Finanzas.Domain;

public static class TransactionValidator
{
    public static IReadOnlyList<string> Validate(Transaction t, Category? category)
    {
        var errors = new List<string>();
        if (t.Amount <= 0) errors.Add("El importe debe ser mayor que cero.");
        if (t.Description.Length > 200) errors.Add("La descripción no puede superar 200 caracteres.");

        if (t.Type == TransactionType.Transferencia)
        {
            if (t.TargetAccountId is null) errors.Add("Una transferencia necesita cuenta de destino.");
            else if (t.TargetAccountId == t.AccountId) errors.Add("La cuenta de origen y destino no pueden ser la misma.");
            if (t.CategoryId is not null) errors.Add("Las transferencias no llevan categoría.");
        }
        else
        {
            if (t.TargetAccountId is not null) errors.Add("Solo las transferencias tienen cuenta de destino.");
            if (category is not null)
            {
                var expected = t.Type == TransactionType.Ingreso ? CategoryKind.Ingreso : CategoryKind.Gasto;
                if (category.Kind != expected) errors.Add($"La categoría '{category.Name}' no es de tipo {expected}.");
            }
        }
        return errors;
    }
}
