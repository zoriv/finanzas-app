using Finanzas.Domain;
using Finanzas.Infrastructure.Auditing;

namespace Finanzas.Tests;

/// <summary>Formato de los valores y agrupación de cambios del registro de actividad.</summary>
public class AuditTrailTests
{
    [Theory]
    [InlineData("Amount", 1234.5, "1.234,50 €")]
    [InlineData("Priority", null, "—")]
    public void Formats_values_in_spanish(string property, object? value, string expected) =>
        Assert.Equal(expected, AuditTrail.Format(property, value is double d ? (decimal)d : value));

    [Fact]
    public void Formats_dates_booleans_and_long_texts()
    {
        Assert.Equal("04/05/2026", AuditTrail.Format("Date", new DateOnly(2026, 5, 4)));
        Assert.Equal("sí", AuditTrail.Format("Archived", true));
        Assert.Equal("«Hola»", AuditTrail.Format("Name", "  Hola "));
        var largo = AuditTrail.Format("Description", new string('x', 60));
        Assert.EndsWith("…»", largo);
        Assert.True(largo.Length <= 42);
    }

    [Fact]
    public void Names_identify_each_kind_of_record()
    {
        Assert.Equal("«Luz» (45,10 €)", AuditTrail.NameOf(new Transaction { Description = "Luz", Amount = 45.1m }));
        Assert.Equal("Sin descripción (1,00 €)", AuditTrail.NameOf(new Transaction { Description = "", Amount = 1 }));
        Assert.Equal("03/2026 (200,00 €)", AuditTrail.NameOf(new Budget { Year = 2026, Month = 3, Limit = 200 }));
    }

    private static AuditTrail.Pending P(AuditAction a, Type t, string owner = "u1", int id = 1) =>
        new(a, t, owner, "x", "", () => id);

    [Fact]
    public void Many_equal_changes_in_one_save_are_summarized_with_the_right_gender()
    {
        var pending = Enumerable.Range(1, 12).Select(i => P(AuditAction.Creado, typeof(Transaction), id: i))
            .Concat(Enumerable.Range(1, 10).Select(i => P(AuditAction.Borrado, typeof(CategoryRule), id: i)))
            .Concat([P(AuditAction.Creado, typeof(Account))]);

        var entries = AuditTrail.Build(pending, DateTime.UtcNow, automatic: false);

        Assert.Equal(3, entries.Count);
        Assert.Contains(entries, e => e.Summary == "12 movimientos creados a la vez" && e.EntityId is null);
        Assert.Contains(entries, e => e.Summary == "10 reglas borradas a la vez");
        Assert.Contains(entries, e => e.EntityType == "Cuenta" && e.EntityId == 1);
    }

    [Fact]
    public void Changes_are_attributed_to_their_owner_and_ownerless_ones_are_skipped()
    {
        var entries = AuditTrail.Build([P(AuditAction.Creado, typeof(Goal_), "a"), P(AuditAction.Creado, typeof(SavingsGoal), "b"),
            P(AuditAction.Creado, typeof(SavingsGoal), "")], DateTime.UtcNow, automatic: true);

        var only = Assert.Single(entries);
        Assert.Equal("b", only.UserId);
        Assert.True(only.Automatic);
    }

    /// <summary>Tipo no auditado: Build no sabría nombrarlo y Capture nunca lo produciría, así que se omite.</summary>
    private sealed class Goal_;
}
