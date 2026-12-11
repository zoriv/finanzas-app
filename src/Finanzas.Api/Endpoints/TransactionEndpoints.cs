using System.Globalization;
using System.Text;
using Finanzas.Domain;
using Finanzas.Infrastructure;
using Finanzas.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using static Finanzas.Api.Endpoints.EndpointHelpers;

namespace Finanzas.Api.Endpoints;

public static class TransactionEndpoints
{
    public static RouteGroupBuilder MapTransactions(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/transactions").WithTags("Movimientos");

        g.MapGet("/", async (FinanzasDbContext db, DateOnly? from, DateOnly? to, int? accountId, int? categoryId, string? q, int? limit) =>
            await Query(db, from, to, accountId, categoryId, q, Math.Clamp(limit ?? 500, 1, 5000)));

        g.MapGet("/export.csv", async (FinanzasDbContext db, DateOnly? from, DateOnly? to, int? accountId, int? categoryId, string? q) =>
        {
            var rows = await Query(db, from, to, accountId, categoryId, q, 100_000);
            var sb = new StringBuilder("Fecha;Tipo;Importe;Cuenta;Destino;Categoría;Descripción\n");
            foreach (var t in rows)
                sb.Append(string.Join(';', t.Date.ToString("yyyy-MM-dd"), t.Type, t.Amount.ToString(CultureInfo.InvariantCulture),
                    Csv(t.AccountName), Csv(t.TargetAccountName), Csv(t.CategoryName), Csv(t.Description))).Append('\n');
            var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
            return Results.File(bytes, "text/csv; charset=utf-8", "zoriv-movimientos.csv");
        });

        g.MapPost("/", async (TransactionInput input, FinanzasDbContext db, CategorizationService categorization) =>
        {
            // Sin categoría explícita, se intenta asignar con las reglas del usuario. Solo al crear:
            // al editar, dejar la categoría vacía es una decisión del usuario y se respeta.
            if (input.CategoryId is null && input.Type != TransactionType.Transferencia)
                input = input with { CategoryId = await categorization.SuggestAsync(input.Description, input.Type) };

            var t = new Transaction();
            if (await Apply(t, input, db) is { } error) return error;
            db.Transactions.Add(t);
            await db.SaveChangesAsync();
            return Results.Created($"/api/transactions/{t.Id}", new { t.Id });
        });

        g.MapPut("/{id:int}", async (int id, TransactionInput input, FinanzasDbContext db) =>
        {
            var t = await db.Transactions.FirstOrDefaultAsync(x => x.Id == id);
            if (t is null) return Results.NotFound();
            if (await Apply(t, input, db) is { } error) return error;
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        g.MapDelete("/{id:int}", async (int id, FinanzasDbContext db) =>
        {
            var t = await db.Transactions.FirstOrDefaultAsync(x => x.Id == id);
            if (t is null) return Results.NotFound();
            db.Transactions.Remove(t);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        return api;
    }

    /// <summary>Movimientos del usuario actual (los filtros globales de EF ya limitan al usuario).</summary>
    public static async Task<List<TransactionView>> Query(
        FinanzasDbContext db, DateOnly? from, DateOnly? to, int? accountId, int? categoryId, string? q, int limit)
    {
        var query = db.Transactions.AsNoTracking()
            .Include(t => t.Account).Include(t => t.TargetAccount).Include(t => t.Category)
            .AsQueryable();
        if (from is not null) query = query.Where(t => t.Date >= from);
        if (to is not null) query = query.Where(t => t.Date <= to);
        if (accountId is not null) query = query.Where(t => t.AccountId == accountId || t.TargetAccountId == accountId);
        if (categoryId is not null) query = query.Where(t => t.CategoryId == categoryId);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var pattern = "%" + q.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            query = query.Where(t => EF.Functions.Like(t.Description, pattern));
        }

        return (await query.OrderByDescending(t => t.Date).ThenByDescending(t => t.Id).Take(limit).ToListAsync())
            .Select(t => new TransactionView(t.Id, t.Date, t.Type, t.Amount, t.Description,
                t.AccountId, t.Account!.Name, t.TargetAccountId, t.TargetAccount?.Name,
                t.CategoryId, t.Category?.Name, t.Category?.Color, t.RecurringTransactionId))
            .ToList();
    }

    /// <summary>
    /// Escapa un valor para CSV y neutraliza la inyección de fórmulas en Excel
    /// (valores que empiezan por =, +, -, @, tabulador o retorno de carro).
    /// </summary>
    public static string Csv(string? s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        if ("=+-@\t\r".Contains(s[0])) s = "'" + s;
        return s.Contains(';') || s.Contains('"') || s.Contains('\n') ? $"\"{s.Replace("\"", "\"\"")}\"" : s;
    }

    private static async Task<IResult?> Apply(Transaction t, TransactionInput input, FinanzasDbContext db)
    {
        // Las consultas están filtradas por usuario: una cuenta o categoría ajena "no existe".
        if (!await db.Accounts.AnyAsync(a => a.Id == input.AccountId)) return Invalid("La cuenta no existe.");
        if (input.TargetAccountId is int target && !await db.Accounts.AnyAsync(a => a.Id == target))
            return Invalid("La cuenta de destino no existe.");
        Category? category = null;
        if (input.CategoryId is int cid && (category = await db.Categories.FirstOrDefaultAsync(c => c.Id == cid)) is null)
            return Invalid("La categoría no existe.");
        if (input.Amount > 1_000_000_000m) return Invalid("Importe fuera de rango.");
        if (input.Date.Year is < 1900 or > 2200) return Invalid("Fecha no válida.");

        t.AccountId = input.AccountId; t.Type = input.Type; t.Amount = Math.Round(input.Amount, 2);
        t.Date = input.Date; t.Description = input.Description?.Trim() ?? "";
        t.CategoryId = input.CategoryId; t.TargetAccountId = input.TargetAccountId;

        var errors = TransactionValidator.Validate(t, category);
        return errors.Count > 0 ? Invalid([.. errors]) : null;
    }
}
