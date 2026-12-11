using Finanzas.Domain;

namespace Finanzas.Infrastructure;

/// <summary>
/// Datos iniciales del usuario actual: categorías por defecto y, opcionalmente, 6 meses de datos de ejemplo.
/// Todo lo que crea queda asignado al usuario de <see cref="FinanzasDbContext.CurrentUserId"/>.
/// </summary>
public static class DemoDataSeeder
{
    private static readonly (string Name, CategoryKind Kind, string Color)[] Defaults =
    [
        ("Nómina", CategoryKind.Ingreso, "#0f9d75"),
        ("Ingresos extra", CategoryKind.Ingreso, "#3fb68b"),
        ("Vivienda", CategoryKind.Gasto, "#2a78d6"),
        ("Supermercado", CategoryKind.Gasto, "#e8833a"),
        ("Transporte", CategoryKind.Gasto, "#8a5cd1"),
        ("Ocio", CategoryKind.Gasto, "#d6457a"),
        ("Restaurantes", CategoryKind.Gasto, "#c9a227"),
        ("Suministros", CategoryKind.Gasto, "#1aa3b8"),
        ("Salud", CategoryKind.Gasto, "#5b8c3a"),
    ];

    /// <summary>Crea las categorías por defecto si el usuario todavía no tiene ninguna.</summary>
    public static void EnsureDefaultCategories(FinanzasDbContext db)
    {
        if (db.Categories.Any()) return;
        db.Categories.AddRange(Defaults.Select(d => new Category { Name = d.Name, Kind = d.Kind, Color = d.Color }));
        db.SaveChanges();
    }

    /// <summary>Crea cuentas, movimientos, presupuestos y metas de ejemplo si el usuario no tiene cuentas.</summary>
    public static bool Seed(FinanzasDbContext db, DateOnly today, int randomSeed = 42)
    {
        if (db.Accounts.Any()) return false;
        EnsureDefaultCategories(db);

        var corriente = new Account { Name = "Cuenta nómina", Type = AccountType.Corriente, InitialBalance = 1500 };
        var ahorro = new Account { Name = "Cuenta ahorro", Type = AccountType.Ahorro, InitialBalance = 6000 };
        var efectivo = new Account { Name = "Cartera", Type = AccountType.Efectivo, InitialBalance = 120 };
        var tarjeta = new Account { Name = "Tarjeta de crédito", Type = AccountType.TarjetaCredito, InitialBalance = 0 };
        db.Accounts.AddRange(corriente, ahorro, efectivo, tarjeta);
        db.SaveChanges();

        // Usa las categorías del usuario; si borró alguna por defecto, los movimientos quedan sin categoría.
        var cats = db.Categories.ToList();
        Category? Cat(string name, CategoryKind kind) => cats.FirstOrDefault(c => c.Name == name && c.Kind == kind);
        var nomina = Cat("Nómina", CategoryKind.Ingreso);
        var extra = Cat("Ingresos extra", CategoryKind.Ingreso);
        var vivienda = Cat("Vivienda", CategoryKind.Gasto);
        var super = Cat("Supermercado", CategoryKind.Gasto);
        var transporte = Cat("Transporte", CategoryKind.Gasto);
        var ocio = Cat("Ocio", CategoryKind.Gasto);
        var restaurantes = Cat("Restaurantes", CategoryKind.Gasto);
        var suministros = Cat("Suministros", CategoryKind.Gasto);
        var salud = Cat("Salud", CategoryKind.Gasto);

        var rnd = new Random(randomSeed);
        decimal R(int min, int max) => Math.Round(min + (decimal)rnd.NextDouble() * (max - min), 2);
        var start = new DateOnly(today.Year, today.Month, 1).AddMonths(-5);

        for (var m = 0; m < 6; m++)
        {
            var month = start.AddMonths(m);
            var days = DateTime.DaysInMonth(month.Year, month.Month);
            DateOnly Day(int d) => month.AddDays(Math.Min(d, days) - 1);
            bool Past(DateOnly d) => d <= today;

            void Add(Account acc, Category? cat, int day, decimal amount, TransactionType type, string desc, Account? target = null)
            {
                var date = Day(day);
                if (!Past(date)) return;
                db.Transactions.Add(new Transaction
                {
                    AccountId = acc.Id, CategoryId = cat?.Id, TargetAccountId = target?.Id,
                    Date = date, Amount = amount, Type = type, Description = desc
                });
            }

            Add(corriente, nomina, 1, 2450, TransactionType.Ingreso, "Nómina");
            Add(corriente, vivienda, 2, 850, TransactionType.Gasto, "Alquiler");
            Add(corriente, suministros, 5, R(60, 95), TransactionType.Gasto, "Luz");
            Add(corriente, suministros, 6, 39.90m, TransactionType.Gasto, "Internet y móvil");
            Add(corriente, null, 3, 300, TransactionType.Transferencia, "Ahorro mensual", ahorro);
            Add(corriente, null, 4, 100, TransactionType.Transferencia, "Retirada cajero", efectivo);
            for (var w = 0; w < 4; w++)
            {
                Add(tarjeta, super, 3 + w * 7, R(45, 110), TransactionType.Gasto, "Compra semanal");
                Add(efectivo, restaurantes, 5 + w * 7, R(12, 45), TransactionType.Gasto, "Comida fuera");
            }
            Add(tarjeta, transporte, 10, R(40, 70), TransactionType.Gasto, "Gasolina");
            Add(corriente, transporte, 1, 20, TransactionType.Gasto, "Abono transporte");
            Add(tarjeta, ocio, 14, R(20, 90), TransactionType.Gasto, "Cine y salidas");
            Add(tarjeta, ocio, 22, 12.99m, TransactionType.Gasto, "Streaming");
            if (m % 2 == 0) Add(corriente, salud, 18, R(25, 80), TransactionType.Gasto, "Farmacia");
            if (m % 3 == 1) Add(corriente, extra, 20, R(150, 400), TransactionType.Ingreso, "Trabajo freelance");
            Add(corriente, null, 25, 0, TransactionType.Transferencia, "Pago tarjeta", tarjeta); // importe se calcula abajo
        }
        db.SaveChanges();

        // El pago de la tarjeta liquida lo gastado con ella en el mes.
        var pagos = db.Transactions.Where(t => t.Description == "Pago tarjeta").ToList();
        foreach (var p in pagos)
        {
            var spent = db.Transactions
                .Where(t => t.AccountId == tarjeta.Id && t.Type == TransactionType.Gasto)
                .AsEnumerable()
                .Where(t => t.Date.Year == p.Date.Year && t.Date.Month == p.Date.Month && t.Date <= p.Date)
                .Sum(t => t.Amount);
            if (spent > 0) p.Amount = spent; else db.Transactions.Remove(p);
        }

        foreach (var (cat, limit) in new[] { (super, 350m), (ocio, 100m), (restaurantes, 120m), (transporte, 110m), (suministros, 140m) })
            if (cat is not null)
                db.Budgets.Add(new Budget { CategoryId = cat.Id, Year = today.Year, Month = today.Month, Limit = limit });

        db.SavingsGoals.AddRange(
            new SavingsGoal { Name = "Fondo de emergencia", TargetAmount = 10000, CurrentAmount = 6000, Deadline = today.AddMonths(12) },
            new SavingsGoal { Name = "Vacaciones", TargetAmount = 1800, CurrentAmount = 650, Deadline = today.AddMonths(6) });

        // Series recurrentes que continúan el patrón de los datos de ejemplo a partir del mes que viene.
        // Empiezan el mes siguiente para no duplicar los movimientos ya generados arriba.
        var nextMonth = new DateOnly(today.Year, today.Month, 1).AddMonths(1);
        RecurringTransaction Series(string desc, Account acc, Category? cat, decimal amount, TransactionType type, int day,
            Account? target = null) => new()
        {
            Description = desc, AccountId = acc.Id, CategoryId = cat?.Id, TargetAccountId = target?.Id,
            Amount = amount, Type = type, Frequency = RecurrenceFrequency.Mensual,
            StartDate = nextMonth.AddDays(day - 1), NextDate = nextMonth.AddDays(day - 1)
        };
        db.RecurringTransactions.AddRange(
            Series("Nómina", corriente, nomina, 2450, TransactionType.Ingreso, 1),
            Series("Alquiler", corriente, vivienda, 850, TransactionType.Gasto, 2),
            Series("Ahorro mensual", corriente, null, 300, TransactionType.Transferencia, 3, ahorro),
            Series("Internet y móvil", corriente, suministros, 39.90m, TransactionType.Gasto, 6),
            Series("Streaming", tarjeta, ocio, 12.99m, TransactionType.Gasto, 22));

        // Reglas de categorización basadas en las descripciones típicas de un extracto.
        void Rule(string pattern, Category? cat, int priority = 100)
        {
            if (cat is not null) db.CategoryRules.Add(new CategoryRule { Pattern = pattern, CategoryId = cat.Id, Priority = priority });
        }
        Rule("mercadona", super); Rule("carrefour", super); Rule("lidl", super); Rule("compra semanal", super);
        Rule("gasolina", transporte); Rule("repsol", transporte); Rule("renfe", transporte); Rule("abono transporte", transporte);
        Rule("farmacia", salud); Rule("netflix", ocio); Rule("spotify", ocio); Rule("cine", ocio);
        Rule("luz", suministros); Rule("iberdrola", suministros); Rule("internet", suministros);
        Rule("alquiler", vivienda); Rule("restaurante", restaurantes); Rule("comida fuera", restaurantes);
        Rule("nomina", nomina, 10); Rule("freelance", extra);

        db.SaveChanges();
        return true;
    }
}
