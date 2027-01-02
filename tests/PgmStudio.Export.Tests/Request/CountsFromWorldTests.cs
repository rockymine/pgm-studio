using PgmStudio.Build.Builder;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Tests;

/// <summary>A paint rule that counts from the shape lays the same pattern on every shape it paints.</summary>
public sealed class CountsFromWorldTests
{
    private const int Top = 11;

    private const string Rules = """
        {"id":"body","material":{"kind":"solid","id":1}},
        {"id":"rings"COUNTS,"material":{"kind":"banded","axis":"inward","stack":{"ending":"cycle","bands":[
            {"material":{"kind":"solid","id":45},"thickness":1},{"material":{"kind":"solid","id":1},"thickness":1}]}}},
        {"id":"stripes"COUNTS,"material":{"kind":"solid","id":24},"masks":[{"kind":"stripes","cellSize":3,"to":0.4}]}
        """;

    private static string Rect(string id, int minX, int minZ, int maxX, int maxZ, int height, string more = "") =>
        $$"""{"id":"{{id}}","type":"rectangle","operation":"add","min_x":{{minX}},"min_z":{{minZ}},"max_x":{{maxX}},"max_z":{{maxZ}},"floor":0,"height":{{height}}{{more}}}""";

    private static string Courts(string countsFrom, bool asTheme)
    {
        var rules = Rules.Replace("COUNTS", countsFrom);
        var theme = asTheme ? ",\"theme\":\"court\"" : "";
        var shapes = string.Join(',', Rect("land", 4, 4, 34, 24, 8), Rect("first", 6, 6, 16, 16, 12, theme), Rect("second", 20, 9, 30, 19, 12, theme));
        var themes = asTheme ? """{"court":{"paint":[RULES]}}""".Replace("RULES", rules) : "null";
        return Layout(shapes, """{"id":"half","mirrors":true,"shapeIds":["land","first","second"]}""", asTheme ? "" : rules, themes);
    }

    private static string Layout(string shapes, string groups, string paint, string themes = "null") => """
        {"symmetry":{"mode":"rot_180","centerX":0,"centerZ":0},
         "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[SHAPES],
            "groups":[GROUPS]}}],
         "themes":THEMES,
         "paint":[PAINT]}
        """.Replace("SHAPES", shapes).Replace("GROUPS", groups).Replace("THEMES", themes).Replace("PAINT", paint);

    private static BuiltWorld Build(string layout) =>
        BuiltWorlds.Of(layout, new MapIntent { Symmetry = new Fold(FoldMode.Rot180) }, pastRefusals: true);

    private static List<int> Court(BuiltWorld map, int minX, int minZ, bool turned = false) =>
        [.. from dx in Enumerable.Range(0, 10) from dz in Enumerable.Range(0, 10)
            let x = minX + dx let z = minZ + dz
            select map.World.GetBlock(turned ? -x - 1 : x, Top, turned ? -z - 1 : z).Id];

    private static string FromShape => $",\"countsFrom\":\"{CountsFrom.Shape}\"";

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Two_courts_at_different_places_carry_the_same_stripes_and_rings(bool asTheme)
    {
        var map = Build(Courts(FromShape, asTheme));
        var first = Court(map, 6, 6);

        await Assert.That(first.Distinct().Order()).IsEquivalentTo([1, 24, 45]);
        await Assert.That(Court(map, 20, 9)).IsEquivalentTo(first, TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(Court(map, 6, 6, turned: true)).IsEquivalentTo(first, TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task Without_the_word_a_rule_counts_from_the_map_as_before()
    {
        var unsaid = Build(Courts("", asTheme: true));
        var said = Build(Courts($",\"countsFrom\":\"{CountsFrom.Map}\"", asTheme: true));

        await Assert.That(Court(unsaid, 20, 9)).IsNotEquivalentTo(Court(unsaid, 6, 6), TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(Court(said, 20, 9)).IsEquivalentTo(Court(unsaid, 20, 9), TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task A_shape_across_the_middle_stays_the_same_on_both_halves(bool mirrors)
    {
        var shapes = string.Join(',', Rect("land", 4, 4, 24, 20, 8), Rect("centre", -6, -6, 6, 6, 12));
        var groups = mirrors ? """{"id":"half","mirrors":true,"shapeIds":["land","centre"]}"""
            : """{"id":"half","mirrors":true,"shapeIds":["land"]},{"id":"mid","mirrors":false,"shapeIds":["centre"]}""";
        var map = Build(Layout(shapes, groups, Rules.Replace("COUNTS", FromShape)));
        var differing = (from x in Enumerable.Range(-6, 12) from z in Enumerable.Range(-6, 12)
                         where map.World.GetBlock(x, Top, z).Id != map.World.GetBlock(-x - 1, Top, -z - 1).Id select (x, z)).ToList();

        await Assert.That(differing).IsEmpty();
    }

    [Test]
    public async Task A_word_that_is_none_and_a_count_on_a_hall_are_said()
    {
        var wrong = SketchLayoutCheck.Check("""{"paint":[{"id":"w","countsFrom":"court","material":{"kind":"solid","id":1}}]}""");

        await Assert.That(wrong.Any(finding => finding.Field == "paint[0].countsFrom")).IsTrue();
    }
}
