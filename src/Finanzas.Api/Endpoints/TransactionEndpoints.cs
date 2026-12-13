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

        // Paginación por cursor ("keyset"): en lugar de saltar N filas (OFFSET, cada vez más lento y que repite o salta
        // movimientos si se añade uno mientras se pagina), se piden los anteriores al último visto según (fecha, id).
        g.MapGet("/page", async (FinanzasDbContext db, DateOnly? from, DateOnly? to, int? accountId, int? categoryId,
            string? q, string? cursor, int? size) =>
        {
            var filtered = Filter(db, from, to, accountId, categoryId, q);
            var pageSize = Math.Clamp(size ?? 50, 1, 200);

            // Totales del filtro completo, no solo de la página, para el resumen sobre la lista.
            var totals = await filtered.GroupBy(_ => 1).Select(x => new
            {
                Count = x.Count(),
                Income = x.Where(t => t.Type == TransactionType.Ingreso).Sum(t => (decimal?)t.Amount) ?? 0,
                Expenses = x.Where(t => t.Type == TransactionType.Gasto).Sum(t => (decimal?)t.Amount) ?? 0,
            }).FirstOrDefaultAsync();

            if (cursor is not null)
            {
                if (!TryParseCursor(cursor, out var cDate, out var cId)) return Invalid("El cursor de paginación no es válido.");
                filtered = filtered.Where(t => t.Date < cDate || (t.Date == cDate && t.Id < cId));
            }

            // Se pide uno de más para saber si hay página siguiente sin otra consulta.
            var rows = await filtered.OrderByDescending(t => t.Date).ThenByDescending(t => t.Id).Take(pageSize + 1).ToListAsync();
            var hasMore = rows.Count > pageSize;
            if (hasMore) rows.RemoveAt(rows.Count - 1);

            return Results.Ok(new TransactionPage(
                rows.Select(ToView).ToList(),
                hasMore ? MakeCursor(rows[^1].Date, rows[^1].Id) : null,
                totals?.Count ?? 0, totals?.Income ?? 0, totals?.Expenses ?? 0));
        });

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

        g.MapDelete("/{id:int}", async (int id, FinanzasDbContext db, AttachmentStorage storage) =>
        {
            var t = await db.Transactions.Include(x => x.Attachments).FirstOrDefaultAsync(x => x.Id == id);
            if (t is null) return Results.NotFound();
            var files = t.Attachments.Select(a => a.StoredName).ToList();
            db.Transactions.Remove(t); // los registros de adjuntos se borran en cascada y quedan en el registro de actividad
            await db.SaveChangesAsync();
            // Los archivos, solo cuando el borrado ya está confirmado en la base de datos.
            foreach (var f in files) storage.Delete(f);
            return Results.NoContent();
        });

        return api;
    }

    /// <summary>Movimientos del usuario actual (los filtros globales de EF ya limitan al usuario).</summary>
    public static async Task<List<TransactionView>> Query(
        FinanzasDbContext db, DateOnly? from, DateOnly? to, int? accountId, int? categoryId, string? q, int limit) =>
        (await Filter(db, from, to, accountId, categoryId, q)
            .OrderByDescending(t => t.Date).ThenByDescending(t => t.Id).Take(limit).ToListAsync())
        .Select(ToView).ToList();

    private static TransactionView ToView(Transaction t) => new(t.Id, t.Date, t.Type, t.Amount, t.Description,
        t.AccountId, t.Account!.Name, t.TargetAccountId, t.TargetAccount?.Name,
        t.CategoryId, t.Category?.Name, t.Category?.Color, t.RecurringTransactionId, t.Attachments.Count);

    /// <summary>Cursor "AAAAMMDD-id" del último movimiento de una página.</summary>
    public static string MakeCursor(DateOnly date, int id) => $"{date:yyyyMMdd}-{id}";

    /// <summary>Interpreta un cursor de <see cref="MakeCursor"/>. Devuelve false si está mal formado.</summary>
    public static bool TryParseCursor(string cursor, out DateOnly date, out int id)
    {
        date = default; id = 0;
        var parts = cursor.Split('-');
        return parts.Length == 2
            && DateOnly.TryParseExact(parts[0], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date)
            && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out id) && id > 0;
    }

    /// <summary>Consulta filtrada (sin ordenar) de los movimientos del usuario, con cuenta, destino y categoría.</summary>
    private static IQueryable<Transaction> Filter(
        FinanzasDbContext db, DateOnly? from, DateOnly? to, int? accountId, int? categoryId, string? q)
    {
        var query = db.Transactions.AsNoTracking()
            .Include(t => t.Account).Include(t => t.TargetAccount).Include(t => t.Category).Include(t => t.Attachments)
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
        return query;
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
