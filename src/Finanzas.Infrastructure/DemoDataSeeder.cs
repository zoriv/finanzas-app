using Finanzas.Domain;

namespace Finanzas.Infrastructure;

/// <summary>Rellena una base de datos vacía con datos de ejemplo de los últimos 6 meses.</summary>
public static class DemoDataSeeder
{
    public static void Seed(FinanzasDbContext db, DateOnly today, int randomSeed = 42)
    {
        if (db.Accounts.Any()) return;

        var corriente = new Account { Name = "Cuenta nómina", Type = AccountType.Corriente, InitialBalance = 1500 };
        var ahorro = new Account { Name = "Cuenta ahorro", Type = AccountType.Ahorro, InitialBalance = 6000 };
        var efectivo = new Account { Name = "Cartera", Type = AccountType.Efectivo, InitialBalance = 120 };
        var tarjeta = new Account { Name = "Tarjeta de crédito", Type = AccountType.TarjetaCredito, InitialBalance = 0 };
        db.Accounts.AddRange(corriente, ahorro, efectivo, tarjeta);

        Category Cat(string n, CategoryKind k, string color) => new() { Name = n, Kind = k, Color = color };
        var nomina = Cat("Nómina", CategoryKind.Ingreso, "#0f9d75");
        var extra = Cat("Ingresos extra", CategoryKind.Ingreso, "#3fb68b");
        var vivienda = Cat("Vivienda", CategoryKind.Gasto, "#2a78d6");
        var super = Cat("Supermercado", CategoryKind.Gasto, "#e8833a");
        var transporte = Cat("Transporte", CategoryKind.Gasto, "#8a5cd1");
        var ocio = Cat("Ocio", CategoryKind.Gasto, "#d6457a");
        var restaurantes = Cat("Restaurantes", CategoryKind.Gasto, "#c9a227");
        var suministros = Cat("Suministros", CategoryKind.Gasto, "#1aa3b8");
        var salud = Cat("Salud", CategoryKind.Gasto, "#5b8c3a");
        db.Categories.AddRange(nomina, extra, vivienda, super, transporte, ocio, restaurantes, suministros, salud);
        db.SaveChanges();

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
            db.Budgets.Add(new Budget { CategoryId = cat.Id, Year = today.Year, Month = today.Month, Limit = limit });

        db.SavingsGoals.AddRange(
            new SavingsGoal { Name = "Fondo de emergencia", TargetAmount = 10000, CurrentAmount = 6000, Deadline = today.AddMonths(12) },
            new SavingsGoal { Name = "Vacaciones", TargetAmount = 1800, CurrentAmount = 650, Deadline = today.AddMonths(6) });

        db.SaveChanges();
    }
}
