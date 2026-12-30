using PgmStudio.Build.Place;
using System.Text.Json;
using PgmStudio.Build.Reading;
using PgmStudio.Criteria;
using PgmStudio.Measures;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

/// <summary>The placement lines and the distance rows they are written from.</summary>
public sealed class PlacementRulesTests
{
    private static string Said(Criterion row) => string.Join('|', row.Name, row.Asks, string.Join(',', row.Subject.Only!), string.Join(',', row.Subject.Without ?? []),
        row.Subject.Part, string.Join(',', row.Against!.Subjects.Select(subject => subject.Word)), string.Join(',', row.Limits), row.Verdict, row.Alias);

    [Test]
    public async Task Every_distance_row_written_as_lines_and_read_back_is_the_same_row()
    {
        var rows = PlacedCriteria.All.Where(PlacementRules.Holds).ToList();

        await Assert.That(rows.Count).IsEqualTo(15);
        foreach (var row in rows) await Assert.That(Said(PlacementRules.CriterionOf(PlacementRules.LinesOf(row)))).IsEqualTo(Said(row));
    }

    [Test]
    public async Task Every_rule_with_a_number_writes_a_line_that_names_one_row_of_the_measures()
    {
        var numbered = CriteriaCatalogue.All.Where(rule => rule.Limits.Count == 1 && rule.Reads is not null).ToList();
        foreach (var rule in numbered)
        {
            var line = PlacementRules.MeasureLineOf(rule)!;
            await Assert.That((line.Least, line.Most)).IsEqualTo((rule.Limits[0].Low, rule.Limits[0].High));
            await Assert.That(Named(line.Measure, line.Way, line.Value, line.At)).IsEqualTo(rule.Reads);
            if (rule.Over is not null) await Assert.That(Named(line.Over!.Measure, line.Over.Way, line.Over.Value, line.Over.At)).IsEqualTo(rule.Over.Reads);
        }
    }

    [Test]
    public async Task Only_these_rules_narrow_what_they_read_in_a_way_their_line_leaves_out()
    {
        var narrowed = CriteriaCatalogue.All.Where(rule => PlacementRules.MeasureLineOf(rule) is not null && !PlacementRules.Holds(rule)
            && (rule.Subject.NotUnder is not null || rule.Subject.Apart is not null || rule.Subject.Face is not null || rule.Subject.Number is not null
                || rule.Against?.Several?.Any(other => other.Without is not null) == true)).Select(rule => rule.Name);

        await Assert.That(narrowed).IsEquivalentTo(["symmetry held", "road laid whole", "path outside buildings", "wool room in corner", "wool door marked"]);
    }

    [Test]
    public async Task A_line_of_the_ways_under_a_new_id_states_its_own_ways()
    {
        var line = new PlacementRuleJson
        {
            Id = "cart way", For = [PlacementRules.MapWord], Measure = MeasureName.Extent, Way = MeasureWay.Across, Value = null,
            At = MeasuredPlaces.Way, From = ["spawn"], To = ["enemy wool"], Via = ["hill"], High = 4, Least = 6,
        };

        var rule = PlacementRules.OwnOf(line)!;

        await Assert.That(rule.Model).IsEqualTo(WayCriteria.WayWideEnough.Name);
        await Assert.That(string.Join('|', string.Join(',', rule.Ways!.From), string.Join(',', rule.Ways.To), string.Join(',', rule.Ways.Via!), rule.Ways.High))
            .IsEqualTo("spawn|enemy wool|hill|4");
    }

    private static MeasureAsked Named(MeasureName? measure, MeasureWay? way, MeasureValue? value, string? at) => MeasureCatalogue.All.Single(row =>
        (row.Asked.Measure, row.Asked.Way, row.Asked.Found) == (measure, way, at) && (value is null || row.Asked.Value == value)).Asked;

    [Test]
    public async Task The_own_lines_example_states_the_studios_lines()
    {
        var file = Path.Combine(RepositoryRoot(), "docs/examples/placement/own-lines.json");
        using var example = JsonDocument.Parse(File.ReadAllText(file));

        await Assert.That(JsonSerializer.Serialize(example.RootElement.GetProperty("body").Deserialize<List<PlacementRuleJson>>()))
            .IsEqualTo(JsonSerializer.Serialize(PlacementRules.All));
    }

    private static string RepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder!.FullName, "PgmStudio.slnx"))) folder = folder.Parent;
        return folder.FullName;
    }
}
