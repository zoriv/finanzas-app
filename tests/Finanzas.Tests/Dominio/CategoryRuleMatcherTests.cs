using Finanzas.Domain;

namespace Finanzas.Tests;

/// <summary>Elección de la regla de categorización que se aplica a una descripción.</summary>
public class CategoryRuleMatcherTests
{
    private static readonly Category Super = new() { Id = 1, Name = "Supermercado", Kind = CategoryKind.Gasto };
    private static readonly Category Ocio = new() { Id = 2, Name = "Ocio", Kind = CategoryKind.Gasto };
    private static readonly Category Nomina = new() { Id = 3, Name = "Nómina", Kind = CategoryKind.Ingreso };

    private static CategoryRule Rule(int id, string pattern, Category cat, RuleMatchType type = RuleMatchType.Contiene, int priority = 100, bool enabled = true) =>
        new() { Id = id, Pattern = pattern, Category = cat, CategoryId = cat.Id, MatchType = type, Priority = priority, Enabled = enabled };

    [Fact]
    public void Contains_rule_ignores_case_and_accents()
    {
        var rules = new[] { Rule(1, "Mercadona", Super) };
        Assert.Equal(1, CategoryRuleMatcher.Match("COMPRA MERCADONA VALÈNCIA", TransactionType.Gasto, rules)?.Id);
    }

    [Theory]
    [InlineData(RuleMatchType.EmpiezaPor, "netflix.com cuota", true)]
    [InlineData(RuleMatchType.EmpiezaPor, "cuota netflix", false)]
    [InlineData(RuleMatchType.Exacto, "  Netflix  ", true)]
    [InlineData(RuleMatchType.Exacto, "netflix premium", false)]
    public void Match_types_behave_as_named(RuleMatchType type, string description, bool expected)
    {
        var rules = new[] { Rule(1, "netflix", Ocio, type) };
        Assert.Equal(expected, CategoryRuleMatcher.Match(description, TransactionType.Gasto, rules) is not null);
    }

    [Fact]
    public void Lower_priority_number_wins_then_longer_pattern()
    {
        var rules = new[]
        {
            Rule(1, "amazon", Super, priority: 100),
            Rule(2, "amazon prime", Ocio, priority: 100), // mismo nivel: gana el patrón más largo (más específico)
        };
        Assert.Equal(2, CategoryRuleMatcher.Match("AMAZON PRIME VIDEO", TransactionType.Gasto, rules)?.Id);

        var withPriority = rules.Append(Rule(3, "amazon", Super, priority: 1)).ToArray();
        Assert.Equal(3, CategoryRuleMatcher.Match("AMAZON PRIME VIDEO", TransactionType.Gasto, withPriority)?.Id);
    }

    [Fact]
    public void Rules_only_apply_to_the_matching_kind_of_category()
    {
        var rules = new[] { Rule(1, "nomina", Nomina) };
        Assert.Null(CategoryRuleMatcher.Match("Nómina diciembre", TransactionType.Gasto, rules));
        Assert.Equal(1, CategoryRuleMatcher.Match("Nómina diciembre", TransactionType.Ingreso, rules)?.Id);
    }

    [Fact]
    public void Disabled_rules_transfers_and_empty_descriptions_never_match()
    {
        Assert.Null(CategoryRuleMatcher.Match("mercadona", TransactionType.Gasto, [Rule(1, "mercadona", Super, enabled: false)]));
        Assert.Null(CategoryRuleMatcher.Match("mercadona", TransactionType.Transferencia, [Rule(1, "mercadona", Super)]));
        Assert.Null(CategoryRuleMatcher.Match("   ", TransactionType.Gasto, [Rule(1, "mercadona", Super)]));
    }
}
