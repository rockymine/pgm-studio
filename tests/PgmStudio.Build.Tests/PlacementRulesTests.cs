using PgmStudio.Build.Place;
using System.Text.Json;
using PgmStudio.Build.Reading;
using PgmStudio.Criteria;
using PgmStudio.Measures;
using PgmStudio.Tests;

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
