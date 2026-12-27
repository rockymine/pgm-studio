using System.Reflection;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Tests;

/// <summary>The rows of every table of checked fields, whichever project states them.</summary>
public sealed class FieldTableTests
{
    private static readonly IReadOnlyDictionary<string, RuleDoc> Rules =
        RuleCatalog.Read(Assemblies()).DistinctBy(rule => rule.Rule).ToDictionary(rule => rule.Rule);

    private static readonly IReadOnlyList<FieldRow> Rows =
        [.. Assemblies().SelectMany(assembly => assembly.GetTypes()).SelectMany(RowsOf)];

    [Test]
    public async Task Every_row_says_what_is_checked()
    {
        await Assert.That(Rows.Count).IsGreaterThan(80);
        await Assert.That(Rows.Where(row => new[] { row.Document, row.Field, row.Noun, row.Taken }.Any(string.IsNullOrWhiteSpace))
            .Select(row => $"{row.Rule} {row.Field}")).IsEmpty();
        await Assert.That(Rows.SelectMany(row => row.Faults).Except(FieldFaults.All)).IsEmpty();
    }

    [Test]
    public async Task Every_row_cites_a_rule() =>
        await Assert.That(Rows.Select(row => row.Rule).Where(rule => !Rules.ContainsKey(rule)).Distinct()).IsEmpty();

    /// <summary>A refusal needs a rule that says what it stops.</summary>
    [Test]
    public async Task A_refusing_row_cites_a_rule_that_stops_the_map() =>
        await Assert.That(Rows.Where(row => row.Verdict == Severity.Refusal && Rules[row.Rule].Stops == RuleStop.None)
            .Select(row => row.Rule).Distinct()).IsEmpty();

    [Test]
    public async Task No_field_is_stated_twice_for_the_same_values() =>
        await Assert.That(Rows.GroupBy(row => (row.Document, row.Field, row.Noun, row.Rule, row.Taken)).Where(same => same.Count() > 1)
            .Select(same => $"{same.Key.Rule} {same.Key.Field}")).IsEmpty();

    private static IEnumerable<Assembly> Assemblies() =>
        new[] { typeof(FieldRow).Assembly, typeof(Services.TreeFields).Assembly, typeof(Export.MapFileCheck).Assembly, typeof(PgmStudio.Build.Place.GoalFields).Assembly,
            typeof(Intent.IntentFields).Assembly, typeof(Pgm.XmlFields).Assembly }.Distinct();

    private static IEnumerable<FieldRow> RowsOf(Type type) =>
        type is { IsAbstract: true, IsSealed: true, ContainsGenericParameters: false }
            ? type.GetProperties(BindingFlags.Public | BindingFlags.Static).Where(property => HoldsRows(property.PropertyType))
                .SelectMany(property => property.GetValue(null) is FieldRow row ? [row] : (IEnumerable<FieldRow>)property.GetValue(null)!)
            : [];

    private static bool HoldsRows(Type type) => typeof(FieldRow).IsAssignableFrom(type) || typeof(IEnumerable<FieldRow>).IsAssignableFrom(type);
}
