using System.Globalization;
using System.Text;
using System.Text.Json.Serialization;
using Finanzas.Api;
using Finanzas.Domain;
using Finanzas.Infrastructure;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Finanzas")
    ?? throw new InvalidOperationException("Falta ConnectionStrings:Finanzas en appsettings.json.");
var serverVersion = ServerVersion.Parse(builder.Configuration["MySqlServerVersion"] ?? "10.4.32-mariadb");
builder.Services.AddDbContext<FinanzasDbContext>(o => o.UseMySql(connectionString, serverVersion));
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<FinanzasDbContext>();
    db.Database.EnsureCreated();
    if (app.Configuration.GetValue("SeedDemoData", true))
        DemoDataSeeder.Seed(db, DateOnly.FromDateTime(DateTime.Today));
}

app.UseExceptionHandler();
app.UseDefaultFiles();
app.UseStaticFiles();

var api = app.MapGroup("/api");

// ---------- Cuentas ----------
api.MapGet("/accounts", async (FinanzasDbContext db) =>
{
    var txs = await db.Transactions.AsNoTracking().ToListAsync();
    var accounts = await db.Accounts.AsNoTracking().OrderBy(a => a.Id).ToListAsync();
    return accounts.Select(a => ToAccountView(a, txs));
});

api.MapPost("/accounts", async (AccountInput input, FinanzasDbContext db) =>
{
    if (string.IsNullOrWhiteSpace(input.Name)) return Invalid("El nombre es obligatorio.");
    var a = new Account { Name = input.Name.Trim(), Type = input.Type, Currency = NormCurrency(input.Currency), InitialBalance = input.InitialBalance };
    db.Accounts.Add(a);
    await db.SaveChangesAsync();
    return Results.Created($"/api/accounts/{a.Id}", ToAccountView(a, []));
});

api.MapPut("/accounts/{id:int}", async (int id, AccountInput input, FinanzasDbContext db) =>
{
    var a = await db.Accounts.FindAsync(id);
    if (a is null) return Results.NotFound();
    if (string.IsNullOrWhiteSpace(input.Name)) return Invalid("El nombre es obligatorio.");
    a.Name = input.Name.Trim(); a.Type = input.Type; a.Currency = NormCurrency(input.Currency);
    a.InitialBalance = input.InitialBalance; a.Archived = input.Archived;
    await db.SaveChangesAsync();
    return Results.NoContent();
});

api.MapDelete("/accounts/{id:int}", async (int id, FinanzasDbContext db) =>
{
    var a = await db.Accounts.FindAsync(id);
    if (a is null) return Results.NotFound();
    db.Accounts.Remove(a);
    await db.SaveChangesAsync();
    return Results.NoContent();
});

// ---------- Categorías ----------
api.MapGet("/categories", async (FinanzasDbContext db) =>
    (await db.Categories.AsNoTracking().ToListAsync()).OrderBy(c => c.Kind).ThenBy(c => c.Name));

api.MapPost("/categories", async (CategoryInput input, FinanzasDbContext db) =>
{
    if (string.IsNullOrWhiteSpace(input.Name)) return Invalid("El nombre es obligatorio.");
    var name = input.Name.Trim();
    if (await db.Categories.AnyAsync(c => c.Name == name && c.Kind == input.Kind)) return Invalid("Ya existe esa categoría.");
    var c = new Category { Name = name, Kind = input.Kind, Color = string.IsNullOrWhiteSpace(input.Color) ? "#2a78d6" : input.Color };
    db.Categories.Add(c);
    await db.SaveChangesAsync();
    return Results.Created($"/api/categories/{c.Id}", c);
});

api.MapDelete("/categories/{id:int}", async (int id, FinanzasDbContext db) =>
{
    var c = await db.Categories.FindAsync(id);
    if (c is null) return Results.NotFound();
    db.Categories.Remove(c);
    await db.SaveChangesAsync();
    return Results.NoContent();
});

// ---------- Movimientos ----------
api.MapGet("/transactions", async (FinanzasDbContext db, DateOnly? from, DateOnly? to, int? accountId, int? categoryId, string? q, int? limit) =>
    (await QueryTransactions(db, from, to, accountId, categoryId, q)).Take(Math.Clamp(limit ?? 500, 1, 5000)));

api.MapGet("/transactions/export.csv", async (FinanzasDbContext db, DateOnly? from, DateOnly? to, int? accountId, int? categoryId, string? q) =>
{
    var rows = await QueryTransactions(db, from, to, accountId, categoryId, q);
    var sb = new StringBuilder("Fecha;Tipo;Importe;Cuenta;Destino;Categoría;Descripción\n");
    foreach (var t in rows)
        sb.Append(string.Join(';', t.Date.ToString("yyyy-MM-dd"), t.Type, t.Amount.ToString(CultureInfo.InvariantCulture),
            Csv(t.AccountName), Csv(t.TargetAccountName), Csv(t.CategoryName), Csv(t.Description))).Append('\n');
    var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
    return Results.File(bytes, "text/csv; charset=utf-8", "movimientos.csv");
});

api.MapPost("/transactions", async (TransactionInput input, FinanzasDbContext db) =>
{
    var t = new Transaction();
    var error = await Apply(t, input, db);
    if (error is not null) return error;
    db.Transactions.Add(t);
    await db.SaveChangesAsync();
    return Results.Created($"/api/transactions/{t.Id}", new { t.Id });
});

api.MapPut("/transactions/{id:int}", async (int id, TransactionInput input, FinanzasDbContext db) =>
{
    var t = await db.Transactions.FindAsync(id);
    if (t is null) return Results.NotFound();
    var error = await Apply(t, input, db);
    if (error is not null) return error;
    await db.SaveChangesAsync();
    return Results.NoContent();
});

api.MapDelete("/transactions/{id:int}", async (int id, FinanzasDbContext db) =>
{
    var n = await db.Transactions.Where(t => t.Id == id).ExecuteDeleteAsync();
    return n == 0 ? Results.NotFound() : Results.NoContent();
});

// ---------- Presupuestos ----------
api.MapGet("/budgets", async (FinanzasDbContext db, int? year, int? month) =>
{
    var (y, m) = YearMonth(year, month);
    return FinanceCalculator.BudgetUsages(
        await db.Budgets.AsNoTracking().Where(b => b.Year == y && b.Month == m).ToListAsync(),
        await db.Transactions.AsNoTracking().ToListAsync(),
        await db.Categories.AsNoTracking().ToListAsync(), y, m);
});

api.MapPost("/budgets", async (BudgetInput input, FinanzasDbContext db) =>
{
    if (input.Limit <= 0) return Invalid("El límite debe ser mayor que cero.");
    if (input.Month is < 1 or > 12) return Invalid("Mes no válido.");
    var cat = await db.Categories.FindAsync(input.CategoryId);
    if (cat is null || cat.Kind != CategoryKind.Gasto) return Invalid("Elige una categoría de gasto.");
    var b = await db.Budgets.FirstOrDefaultAsync(x => x.CategoryId == input.CategoryId && x.Year == input.Year && x.Month == input.Month);
    if (b is null) db.Budgets.Add(b = new Budget { CategoryId = input.CategoryId, Year = input.Year, Month = input.Month });
    b.Limit = input.Limit;
    await db.SaveChangesAsync();
    return Results.Ok(new { b.Id });
});

api.MapPost("/budgets/copy-previous", async (FinanzasDbContext db, int? year, int? month) =>
{
    var (y, m) = YearMonth(year, month);
    var prev = new DateOnly(y, m, 1).AddMonths(-1);
    var existing = await db.Budgets.Where(b => b.Year == y && b.Month == m).Select(b => b.CategoryId).ToListAsync();
    var toCopy = await db.Budgets.Where(b => b.Year == prev.Year && b.Month == prev.Month && !existing.Contains(b.CategoryId)).ToListAsync();
    db.Budgets.AddRange(toCopy.Select(b => new Budget { CategoryId = b.CategoryId, Year = y, Month = m, Limit = b.Limit }));
    await db.SaveChangesAsync();
    return Results.Ok(new { copied = toCopy.Count });
});

api.MapDelete("/budgets/{id:int}", async (int id, FinanzasDbContext db) =>
{
    var n = await db.Budgets.Where(b => b.Id == id).ExecuteDeleteAsync();
    return n == 0 ? Results.NotFound() : Results.NoContent();
});

// ---------- Metas de ahorro ----------
api.MapGet("/goals", async (FinanzasDbContext db) =>
{
    var today = DateOnly.FromDateTime(DateTime.Today);
    return (await db.SavingsGoals.AsNoTracking().ToListAsync()).Select(g => ToGoalView(g, today));
});

api.MapPost("/goals", async (GoalInput input, FinanzasDbContext db) =>
{
    if (string.IsNullOrWhiteSpace(input.Name) || input.TargetAmount <= 0 || input.CurrentAmount < 0)
        return Invalid("Indica un nombre, un objetivo positivo y un importe actual no negativo.");
    var g = new SavingsGoal { Name = input.Name.Trim(), TargetAmount = input.TargetAmount, CurrentAmount = input.CurrentAmount, Deadline = input.Deadline };
    db.SavingsGoals.Add(g);
    await db.SaveChangesAsync();
    return Results.Created($"/api/goals/{g.Id}", ToGoalView(g, DateOnly.FromDateTime(DateTime.Today)));
});

api.MapPost("/goals/{id:int}/contribute", async (int id, ContributionInput input, FinanzasDbContext db) =>
{
    var g = await db.SavingsGoals.FindAsync(id);
    if (g is null) return Results.NotFound();
    if (input.Amount == 0) return Invalid("El importe no puede ser cero.");
    g.CurrentAmount = Math.Max(0, g.CurrentAmount + input.Amount);
    await db.SaveChangesAsync();
    return Results.Ok(ToGoalView(g, DateOnly.FromDateTime(DateTime.Today)));
});

api.MapDelete("/goals/{id:int}", async (int id, FinanzasDbContext db) =>
{
    var n = await db.SavingsGoals.Where(g => g.Id == id).ExecuteDeleteAsync();
    return n == 0 ? Results.NotFound() : Results.NoContent();
});

// ---------- Panel ----------
api.MapGet("/dashboard", async (FinanzasDbContext db, int? year, int? month) =>
{
    var (y, m) = YearMonth(year, month);
    var txs = await db.Transactions.AsNoTracking().ToListAsync();
    var accounts = await db.Accounts.AsNoTracking().OrderBy(a => a.Id).ToListAsync();
    var categories = await db.Categories.AsNoTracking().ToListAsync();
    var budgets = await db.Budgets.AsNoTracking().Where(b => b.Year == y && b.Month == m).ToListAsync();
    var endOfMonth = new DateOnly(y, m, DateTime.DaysInMonth(y, m));

    return new DashboardView(
        FinanceCalculator.NetWorth(accounts, txs),
        FinanceCalculator.Summarize(txs, y, m),
        FinanceCalculator.Trend(txs, endOfMonth, 6),
        FinanceCalculator.NetWorthHistory(accounts, txs, endOfMonth, 6),
        FinanceCalculator.ExpensesByCategory(txs, categories, y, m),
        FinanceCalculator.BudgetUsages(budgets, txs, categories, y, m),
        accounts.Where(a => !a.Archived).Select(a => ToAccountView(a, txs)).ToList(),
        (await QueryTransactions(db, null, endOfMonth, null, null, null)).Take(8).ToList());
});

app.Run();

// ---------- Utilidades ----------
static IResult Invalid(params string[] errors) =>
    Results.ValidationProblem(new Dictionary<string, string[]> { ["errores"] = errors });

static string NormCurrency(string? c)
{
    var s = string.IsNullOrWhiteSpace(c) ? "EUR" : c.Trim().ToUpperInvariant();
    return s.Length > 3 ? s[..3] : s;
}

static (int, int) YearMonth(int? year, int? month)
{
    var today = DateTime.Today;
    return (year ?? today.Year, month is >= 1 and <= 12 ? month.Value : today.Month);
}

static string Csv(string? s) =>
    s is null ? "" : s.Contains(';') || s.Contains('"') || s.Contains('\n') ? $"\"{s.Replace("\"", "\"\"")}\"" : s;

static AccountView ToAccountView(Account a, IReadOnlyCollection<Transaction> txs) =>
    new(a.Id, a.Name, a.Type, a.Currency, a.InitialBalance, FinanceCalculator.Balance(a, txs), a.Archived);

static GoalView ToGoalView(SavingsGoal g, DateOnly today) =>
    new(g.Id, g.Name, g.TargetAmount, g.CurrentAmount, g.Deadline, g.Progress, g.Completed,
        FinanceCalculator.MonthlyContributionNeeded(g, today));

static async Task<List<TransactionView>> QueryTransactions(
    FinanzasDbContext db, DateOnly? from, DateOnly? to, int? accountId, int? categoryId, string? q)
{
    var query = db.Transactions.AsNoTracking()
        .Include(t => t.Account).Include(t => t.TargetAccount).Include(t => t.Category)
        .AsQueryable();
    if (from is not null) query = query.Where(t => t.Date >= from);
    if (to is not null) query = query.Where(t => t.Date <= to);
    if (accountId is not null) query = query.Where(t => t.AccountId == accountId || t.TargetAccountId == accountId);
    if (categoryId is not null) query = query.Where(t => t.CategoryId == categoryId);
    if (!string.IsNullOrWhiteSpace(q)) query = query.Where(t => EF.Functions.Like(t.Description, $"%{q.Trim()}%"));

    return (await query.OrderByDescending(t => t.Date).ThenByDescending(t => t.Id).ToListAsync())
        .Select(t => new TransactionView(t.Id, t.Date, t.Type, t.Amount, t.Description,
            t.AccountId, t.Account!.Name, t.TargetAccountId, t.TargetAccount?.Name,
            t.CategoryId, t.Category?.Name, t.Category?.Color))
        .ToList();
}

static async Task<IResult?> Apply(Transaction t, TransactionInput input, FinanzasDbContext db)
{
    if (!await db.Accounts.AnyAsync(a => a.Id == input.AccountId)) return Invalid("La cuenta no existe.");
    if (input.TargetAccountId is int target && !await db.Accounts.AnyAsync(a => a.Id == target))
        return Invalid("La cuenta de destino no existe.");
    Category? category = null;
    if (input.CategoryId is int cid && (category = await db.Categories.FindAsync(cid)) is null)
        return Invalid("La categoría no existe.");

    t.AccountId = input.AccountId; t.Type = input.Type; t.Amount = Math.Round(input.Amount, 2);
    t.Date = input.Date; t.Description = input.Description?.Trim() ?? "";
    t.CategoryId = input.CategoryId; t.TargetAccountId = input.TargetAccountId;

    var errors = TransactionValidator.Validate(t, category);
    return errors.Count > 0 ? Invalid([.. errors]) : null;
}

public partial class Program;
