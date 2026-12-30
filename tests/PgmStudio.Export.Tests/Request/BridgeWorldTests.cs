using PgmStudio.Build.Builder;
using PgmStudio.Criteria;
using PgmStudio.Intent;
using PgmStudio.Measures;

namespace PgmStudio.Export.Tests;

/// <summary>A road 5 wide led over a pool 7 wide, with and without a stated recipe labelled bridge.</summary>
public sealed class BridgeWorldTests
{
    private static string Pool(int level) =>
        $$"""{"kind":"fluid","id":"mere","shape":"pool","outline":{"type":"rectangle","min_x":-3,"min_z":-20,"max_x":3,"max_z":20},"shallows":1,"depth":3,"level":{{level}}}""";

    private static (string Kind, string Recipe) Deck(string label, int rise) =>
        Blocks(label, Planks(x => Math.Abs(x) > 4 ? 0 : rise));

    private static (string Kind, string Recipe) Blocks(string label, IEnumerable<(int X, int Y, int Z)> blocks) =>
        (label, $$"""{"kind":"blocks","parts":[{"name":"body","blocks":[{{string.Join(",", blocks.Select(block => $"[{block.X},{block.Y},{block.Z},5,0]"))}}]}]}""");

    private static IEnumerable<(int X, int Y, int Z)> Planks(Func<int, int> rise) =>
        from x in Enumerable.Range(-6, 13) from z in Enumerable.Range(-2, 5) select (x, rise(x), z);

    private static (BuiltWorld Map, IReadOnlyList<string> Unmet) Built(int? water, (string Kind, string Recipe)? span = null, int at = 0)
    {
        List<string> pieces = [];
        if (water is { } level) pieces.Add(Pool(level));
        if (span is { } built) pieces.Add("{\"kind\":\"" + built.Kind + "\",\"id\":\"span\",\"recipe\":\"span\",\"x\":0,\"z\":0,\"height\":{\"at\":" + at + "}}");
        var recipes = span is { } stated ? "\"recipes\":{\"span\":" + stated.Recipe + "}," : "";
        var layout = "{\"dressing\":{" + recipes + "\"pieces\":[" + string.Join(",", pieces) + "]},\"paint\":[" +
            """{"id":"way","label":"path","material":{"kind":"solid","id":4},"outline":{"type":"polyline","vertices":[[-24,0],[24,0]],"radius":2}}""" +
            "],\"layers\":[{\"id\":\"ground\",\"base_y\":0,\"layout\":{\"shapes\":[{\"id\":\"plate\",\"type\":\"rectangle\",\"operation\":\"add\",\"min_x\":-24,\"min_z\":-24,\"max_x\":24,\"max_z\":24,\"height\":10}],\"groups\":[]}}]}";
        var map = BuiltWorlds.Of(layout, new MapIntent(), pastRefusals: true);
        var space = new Space(map.Provenance, map.World, Surface: map.Surface, Layout: new StatedLayout([], Pieces: map.Dressing.WholeStamps));
        return (map, [.. CriteriaCatalogue.Judge(space, PathCriteria.All).Where(judged => !judged.Met).Select(judged => judged.Criterion.Name).Distinct().Order()]);
    }

    [Test]
    [Arguments(10)]
    [Arguments(9)]
    [Arguments(8)]
    [Arguments(7)]
    public async Task A_road_over_water_that_is_low_or_level_complains_of_the_water(int level)
    {
        await Assert.That(Built(level).Unmet).Contains(PathCriteria.RoadStaysDry.Name);
    }

    [Test]
    [Arguments(9, 0)]
    [Arguments(9, 1)]
    public async Task A_bridge_takes_the_road_across_without_a_complaint(int at, int rise)
    {
        var (map, unmet) = Built(8, Deck("bridge", rise), at);

        await Assert.That((map.Declined ?? []).Where(finding => finding.Declines)).IsEmpty();
        await Assert.That(string.Join(", ", unmet)).IsEqualTo("");
    }

    [Test]
    public async Task An_arch_that_rises_one_block_at_a_time_is_walked_without_a_complaint()
    {
        var (_, unmet) = Built(8, Blocks("bridge", Planks(x => Math.Min(3, 6 - Math.Abs(x)))), 9);

        await Assert.That(string.Join(", ", unmet)).IsEqualTo("");
    }

    [Test]
    public async Task A_covered_bridge_is_walked_on_its_deck_and_not_on_its_roof()
    {
        var posts = from x in new[] { -6, 6 } from z in new[] { -2, 2 } from y in Enumerable.Range(1, 3) select (x, y, z);
        var (_, unmet) = Built(8, Blocks("bridge", Planks(_ => 0).Concat(posts).Concat(Planks(_ => 4))), 9);

        await Assert.That(string.Join(", ", unmet)).IsEqualTo("");
    }

    [Test]
    public async Task A_road_passing_under_a_bridge_over_dry_ground_stays_on_the_ground()
    {
        var overpass = from x in Enumerable.Range(-2, 5) from z in Enumerable.Range(-8, 17) select (x, 0, z);
        var (_, unmet) = Built(null, Blocks("bridge", overpass), 13);

        await Assert.That(string.Join(", ", unmet)).IsEqualTo("");
    }

    [Test]
    public async Task A_hump_of_two_blocks_in_one_step_is_a_complaint_as_on_land()
    {
        var (_, unmet) = Built(8, Deck("bridge", 2), 9);

        await Assert.That(string.Join(", ", unmet)).IsEqualTo(PathCriteria.PathWalkedAlong.Name);
    }

    [Test]
    public async Task The_same_recipe_labelled_object_is_still_declined_over_a_road()
    {
        var (map, _) = Built(8, Deck("object", 0), 9);

        await Assert.That((map.Declined ?? []).Where(finding => finding.Declines)).IsNotEmpty();
    }
}
