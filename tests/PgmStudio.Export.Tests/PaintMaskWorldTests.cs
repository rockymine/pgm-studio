using PgmStudio.Build.Builder;
using PgmStudio.Geom;
using PgmStudio.Intent;

namespace PgmStudio.Export.Tests;

/// <summary>Where the masks of a paint rule lay it in a built map: on, over, under, beside and round caves and other blocks.</summary>
public sealed class PaintMaskWorldTests
{
    private const int Stone = 1, Cobble = 4, Sand = 12, Ladder = 65, Clay = 82;

    private const string Hill =
        """
        {"modifiers":[{"id":"hill","op":"level","top":30,"inner":1,"outer":1,"mask":{"areas":[{"type":"polygon","vertices":[[-20,-20],[20,-20],[20,20],[-20,20]]}],"mirror":false}},
                      {"id":"adit","op":"chamber","floor":10,"height":6,"dress":false,"mask":{"areas":[{"type":"ellipse","center_x":0.5,"center_z":0.5,"radius":7}],"mirror":false}}],
         "paint":[{"id":"lay","material":{"kind":"solid","id":82},"masks":[MASKS]}],
         "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
           {"id":"plate","type":"rectangle","operation":"add","min_x":-24,"min_z":-24,"max_x":24,"max_z":24,"height":10}],"groups":[]}}]}
        """;

    private static BuiltWorld Built(string layout) => BuiltWorlds.Of(layout, new MapIntent(), pastRefusals: true);

    private static HashSet<BlockPlace> Blocks(BuiltWorld map, int id) =>
        [.. map.Surface!.Keys.SelectMany(cell => Enumerable.Range(0, 60).Where(y => map.World.GetBlock(cell.X, y, cell.Z).Id == id).Select(y => new BlockPlace(cell.X, y, cell.Z)))];

    private static HashSet<BlockPlace> Cave(BuiltWorld map) =>
        [.. map.Surface!.Keys.SelectMany(cell => Enumerable.Range(1, map.Surface[cell] - 2).Where(y => map.World.GetBlock(cell.X, y, cell.Z).Id == 0).Select(y => new BlockPlace(cell.X, y, cell.Z)))];

    private static double Away(BlockPlace one, BlockPlace other) =>
        Math.Sqrt(Math.Pow(one.X - other.X, 2) + Math.Pow(one.Y - other.Y, 2) + Math.Pow(one.Z - other.Z, 2));

    [Test]
    [Arguments("above", 1)]
    [Arguments("above", 3)]
    [Arguments("below", 1)]
    [Arguments("beside", 1)]
    [Arguments("around", 2)]
    public async Task A_rule_finds_the_ground_on_each_side_of_a_cave_by_its_id(string side, int within)
    {
        var map = Built(Hill.Replace("MASKS", $$"""{"kind":"blocks","of":"adit","side":"{{side}}","within":{{within}}}"""));
        var cave = Cave(map);
        var painted = Blocks(map, Clay);
        bool Found(BlockPlace at) => side switch
        {
            "above" => Enumerable.Range(1, within).Any(up => cave.Contains(at with { Y = at.Y + up })),
            "below" => Enumerable.Range(1, within).Any(down => cave.Contains(at with { Y = at.Y - down })),
            "beside" => cave.Any(open => open.Y == at.Y && Away(open, at) <= within),
            _ => cave.Any(open => Away(open, at) <= within),
        };
        var ground = Blocks(map, Stone).Union(painted).Where(at => Math.Abs(at.X) < 12 && Math.Abs(at.Z) < 12 && at.Y is > 5 and < 25);

        await Assert.That(cave.Count).IsGreaterThan(300);
        await Assert.That(painted).IsNotEmpty();
        await Assert.That(painted).IsEquivalentTo(ground.Where(Found));
    }

    [Test]
    public async Task A_rule_under_open_air_paints_the_floor_of_a_cave_and_the_top_of_the_hill()
    {
        var map = Built(Hill.Replace("MASKS", """{"kind":"blocks","blocks":["air"],"side":"above"}"""));
        var painted = Blocks(map, Clay);
        var below = Built(Hill.Replace("MASKS", """{"kind":"blocks","blocks":["air"],"side":"above"},{"kind":"height","to":14}"""));

        await Assert.That(painted.Where(at => at is { X: 0, Z: 0 }).Select(at => at.Y).Order()).IsEquivalentTo([9, 29]);
        await Assert.That(Blocks(below, Clay).Where(at => at is { X: 0, Z: 0 }).Select(at => at.Y)).IsEquivalentTo([9]);
    }

    [Test]
    public async Task A_mask_without_a_side_takes_blocks_away_and_leaves_the_rule_on_the_top()
    {
        var none = Built(Hill.Replace("MASKS", """{"kind":"blocks","of":"adit","side":"above","not":true}"""));
        var deep = Built(Hill.Replace("MASKS", """{"kind":"depth","from":2,"to":4}"""));

        await Assert.That(Blocks(none, Clay).Count).IsEqualTo(none.Surface!.Count);
        await Assert.That(Blocks(deep, Clay).Where(at => at is { X: 0, Z: 0 }).Select(at => at.Y).Order()).IsEquivalentTo([26, 27, 28]);
    }

    private const string Plate =
        """
        {"paint":[RULES],
         "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
           {"id":"plate","type":"rectangle","operation":"add","min_x":-12,"min_z":-12,"max_x":12,"max_z":12,"height":20},
           {"id":"yard","type":"rectangle","operation":"add","min_x":6,"min_z":6,"max_x":10,"max_z":10,"height":20,"material":{"kind":"solid","id":4}}],"groups":[]}},
          {"id":"deck","base_y":21,"layout":{"shapes":[
           {"id":"d","type":"rectangle","operation":"add","min_x":-10,"min_z":-10,"max_x":-4,"max_z":-4,"height":1}],"groups":[]}}]}
        """;

    [Test]
    [Arguments("above", new[] { 19, 21 })]
    [Arguments("below", new[] { 21 })]
    [Arguments("around", new[] { 19, 21 })]
    public async Task The_air_under_a_deck_is_found_from_every_side_of_it(string side, int[] courses)
    {
        var map = Built(Plate.Replace("RULES", $$"""{"id":"lay","material":{"kind":"solid","id":82},"masks":[{"kind":"blocks","blocks":["air"],"side":"{{side}}"}]}"""));

        await Assert.That(Blocks(map, Clay).Where(at => at is { X: -7, Z: -7 }).Select(at => at.Y).Order()).IsEquivalentTo(courses);
    }

    [Test]
    public async Task The_ladder_of_a_shaft_is_found_and_never_painted()
    {
        const string shaft = """{"id":"adit","op":"shaft","floor":4,"dress":false,""";
        var layout = Hill.Replace("""{"id":"adit","op":"chamber","floor":10,"height":6,"dress":false,""", shaft).Replace("\"radius\":7", "\"radius\":4");
        var bare = Blocks(Built(layout.Replace("MASKS", """{"kind":"blocks","blocks":["glass"],"side":"above"}""")), Ladder);
        await Assert.That(bare.Count).IsGreaterThan(10);

        foreach (var (side, wanted) in new[]
        {
            ("above", bare.Select(rung => rung with { Y = rung.Y - 1 })),
            ("below", bare.Select(rung => rung with { Y = rung.Y + 1 })),
            ("around", bare.SelectMany(rung => new[] { rung with { Y = rung.Y - 1 }, rung with { Y = rung.Y + 1 }, rung with { X = rung.X - 1 }, rung with { X = rung.X + 1 }, rung with { Z = rung.Z - 1 }, rung with { Z = rung.Z + 1 } })),
        })
        {
            var map = Built(layout.Replace("MASKS", $$"""{"kind":"blocks","blocks":["ladder"],"side":"{{side}}"}"""));
            var painted = Blocks(map, Clay);
            var ground = Blocks(map, Stone).Union(painted);

            await Assert.That(Blocks(map, Ladder)).IsEquivalentTo(bare);
            await Assert.That(painted).IsEquivalentTo(wanted.Distinct().Where(ground.Contains)).Because(side);
        }
    }

    [Test]
    public async Task A_rule_with_an_outline_paints_a_shape_of_its_own_material_and_nothing_outside_the_outline()
    {
        const string rule = """{"id":"lay","material":{"kind":"solid","id":82},"outline":{"type":"rectangle","min_x":0,"min_z":0,"max_x":9,"max_z":9}}""";

        await Assert.That(Blocks(Built(Plate.Replace("RULES", rule)), Clay))
            .IsEquivalentTo(ColumnRect.FromSize(0, 0, 9, 9).Cells().Select(cell => new BlockPlace(cell.X, 19, cell.Z)));
    }

    [Test]
    public async Task A_rule_looks_for_its_blocks_before_it_lays_any()
    {
        const string rules = """
            {"id":"spot","material":{"kind":"solid","id":82},"outline":{"type":"rectangle","min_x":0,"min_z":0,"max_x":1,"max_z":1}},
            {"id":"ring","material":{"kind":"solid","id":82},"masks":[{"kind":"depth","to":1},{"kind":"blocks","blocks":["clay"],"side":"around"}]}
            """;

        await Assert.That(Blocks(Built(Plate.Replace("RULES", rules)), Clay))
            .IsEquivalentTo([new BlockPlace(0, 19, 0), new(1, 19, 0), new(-1, 19, 0), new(0, 19, 1), new(0, 19, -1)]);
    }

    [Test]
    public async Task On_blocks_of_one_name_a_deep_rule_changes_those_courses_alone()
    {
        const string rules = """
            {"id":"top","material":{"kind":"solid","id":4},"outline":{"type":"rectangle","min_x":-3,"min_z":-3,"max_x":3,"max_z":3}},
            {"id":"lay","material":{"kind":"solid","id":82},"outline":{"type":"rectangle","min_x":-5,"min_z":-3,"max_x":3,"max_z":3},"masks":[{"kind":"depth","to":2},{"kind":"blocks","blocks":["cobblestone"]}]}
            """;

        await Assert.That(Blocks(Built(Plate.Replace("RULES", rules)), Clay))
            .IsEquivalentTo(ColumnRect.FromSize(-3, -3, 6, 6).Cells().Select(cell => new BlockPlace(cell.X, 19, cell.Z)));
    }
}
