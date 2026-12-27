using System.Text.Json.Serialization;
using PgmStudio.Criteria;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>A line about where a thing may stand: it stands where every mask holds at every column of its foot.</summary>
public sealed class PlacementRuleJson
{
    /// <summary>What the line is called; a later line of the same id counts for what it is for.</summary>
    [JsonPropertyName("id")] public string Id { get; set; } = "";

    /// <summary>The kinds, uses, ids or recipe names it is asked of.</summary>
    [JsonPropertyName("for")] public List<string> For { get; set; } = [];

    /// <summary>What has to hold, asked at the top block of ground under the foot; none exempts.</summary>
    [JsonPropertyName("masks"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<PaintMaskJson>? Masks { get; set; }
}

/// <summary>The studio's own lines, written from the distance rows of <see cref="PropCriteria"/> and read back into them.</summary>
public static class PlacementRules
{
    /// <summary>The line ids a map may add to but not replace.</summary>
    public static readonly string[] Fixed = ["off goal", "off goal marker", "clear of the match", "off door approach", "off kept clear"];

    private static readonly Criterion[] Rows = [.. PropCriteria.All.Where(row => row.Against is not null && row.Limits.Count > 0 && row.Reads?.Measure == MeasureName.Distance)];

    /// <summary>Whether <paramref name="row"/> is one the lines say.</summary>
    public static bool Holds(Criterion row) => Array.IndexOf(Rows, row) >= 0;

    /// <summary>The id a distance row's line has.</summary>
    public static string IdOf(Criterion row) => row.Name switch
    {
        "prop keeps clear" => "clear of the match",
        "prop off paving" => "off path",
        "prop back from road" => "back from path",
        var name => name.StartsWith("prop ", StringComparison.Ordinal) ? name["prop ".Length..] : name,
    };

    /// <summary>The line that says what <paramref name="row"/> says of the kinds it is asked of.</summary>
    public static PlacementRuleJson LineOf(Criterion row)
    {
        var within = row.Limits[0].Low!.Value - 1;
        var masks = row.Against!.Subjects.Select(subject => new PaintMaskJson
        {
            Kind = MaskKinds.Blocks, Of = subject.Word, Side = MaskSides.Across, Within = within, Not = true,
        }).ToList();
        return new PlacementRuleJson { Id = IdOf(row), For = [.. row.Subject.Only!], Masks = masks };
    }

    /// <summary>The lines of <paramref name="row"/>: what it says, then the exemptions of the uses it leaves out.</summary>
    public static IReadOnlyList<PlacementRuleJson> LinesOf(Criterion row) =>
        row.Subject.Without is { } without ? [LineOf(row), new PlacementRuleJson { Id = IdOf(row), For = [.. without] }] : [LineOf(row)];

    /// <summary>Every studio line, in the order asked.</summary>
    public static IReadOnlyList<PlacementRuleJson> All { get; } = [.. Rows.SelectMany(LinesOf)];

    /// <summary>The row the lines of one id make: the first asks, a later one exempts.</summary>
    /// <param name="lines">The lines of one studio id, in order.</param>
    public static Criterion CriterionOf(IReadOnlyList<PlacementRuleJson> lines)
    {
        var said = lines[0];
        var row = Rows.Single(each => IdOf(each) == said.Id);
        var against = said.Masks!.Select(mask => mask.Of!).ToList();
        var exempt = lines.Skip(1).Where(line => line.Masks is null).SelectMany(line => line.For).ToList();
        var limit = row.Limits[0];
        return row with
        {
            Subject = row.Subject with { Only = [.. said.For], Without = exempt.Count > 0 ? exempt : null },
            Against = against is [var one] ? new Other(one) : Other.AnyOf(against),
            Limits = [limit with { Low = said.Masks![0].Within!.Value + 1 }],
        };
    }
}
