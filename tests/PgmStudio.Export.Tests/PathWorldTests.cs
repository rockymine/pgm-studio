using PgmStudio.Build.Builder;
using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Tests;

/// <summary>What a paint rule marked as a path colours in a built map, and what keeps off it.</summary>
public sealed class PathWorldTests
{
    private const string Way = """{"id":"way","label":"path","material":{"kind":"solid","id":4},"outline":{"type":"polyline","vertices":[[-6,0],[6,0]],"radius":1.5}MASKS}""";

    private const string Ridge = """
        {"modifiers":[{"id":"adit","op":"chamber","floor":10,"height":6,"dress":false,"mask":{"areas":[{"type":"ellipse","center_x":0.5,"center_z":0.5,"radius":9}],"mirror":false}}],
         "paint":[WAY],
         "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
           {"id":"plate","type":"rectangle","operation":"add","min_x":-24,"min_z":-24,"max_x":24,"max_z":24,"height":26},
           {"id":"ridge","type":"rectangle","operation":"add","min_x":-24,"min_z":0,"max_x":24,"max_z":24,"height":40}],"groups":[]}}]}
        """;

    private const string Flat = """
        {"paint":[WAY],"layers":[{"id":"ground","base_y":0,"layout":{"shapes":[{"id":"plate","type":"rectangle","operation":"add","min_x":-20,"min_z":-20,"max_x":20,"max_z":20,"height":6}],"groups":[]}}]}
        """;

    private static BuiltWorld Built(string layout, string masks = "", MapIntent? intent = null) =>
        BuiltWorlds.Of(layout.Replace("WAY", Way.Replace("MASKS", masks)), intent ?? new MapIntent(), pastRefusals: true);

    private static HashSet<BlockPlace> Cobble(BuiltWorld map) =>
        [.. from cell in map.Surface.Keys from y in Enumerable.Range(0, 50) where map.World.GetBlock(cell.X, y, cell.Z).Id == Blocks.Cobblestone select new BlockPlace(cell.X, y, cell.Z)];

    private static bool TiltIsFound(BuiltWorld map) =>
        CriteriaCatalogue.Judge(new Measures.Space(map.Provenance, map.World, Surface: map.Surface), PathCriteria.PathLevelAcross).Any(judged => !judged.Met);

    [Test]
    public async Task A_path_on_the_floor_of_a_cave_is_level_where_the_hill_above_it_is_not()
    {
        var floor = Built(Ridge, ""","masks":[{"kind":"blocks","blocks":["air"],"side":"above"},{"kind":"height","to":14}]""");
        var top = Built(Ridge);

        await Assert.That(Cobble(floor).Select(at => at.Y).Distinct()).IsEquivalentTo([9]);
        await Assert.That(TiltIsFound(top)).IsTrue();
        await Assert.That(TiltIsFound(floor)).IsFalse();
    }

    [Test]
    public async Task A_path_runs_under_the_lintel_of_a_drawn_object()
    {
        var map = Built("""
            {"paint":[WAY],"layers":[
              {"id":"ground","base_y":0,"layout":{"shapes":[{"id":"plate","type":"rectangle","operation":"add","min_x":-20,"min_z":-20,"max_x":20,"max_z":20,"height":6}],"groups":[]}},
              {"id":"gate","base_y":12,"thing":"gate","layout":{"shapes":[{"id":"lintel","type":"rectangle","operation":"add","min_x":-2,"min_z":-8,"max_x":2,"max_z":8,"height":2,"material":{"kind":"solid","id":98}}],"groups":[]}}]}
            """);

        await Assert.That(map.World.GetBlock(0, 13, 0).Id).IsEqualTo(98);
        await Assert.That(Cobble(map).Select(at => at.Y).Distinct()).IsEquivalentTo([5]);
        await Assert.That(map.World.GetBlock(0, 5, 0).Id).IsEqualTo(Blocks.Cobblestone);
    }

    [Test]
    [Arguments(6)]
    [Arguments(9)]
    public async Task A_path_held_under_a_deck_stays_whole_when_its_ground_is_raised(int height)
    {
        var map = Built("""
            {"paint":[WAY],"layers":[
              {"id":"ground","base_y":0,"layout":{"shapes":[{"id":"plate","type":"rectangle","operation":"add","min_x":-20,"min_z":-20,"max_x":20,"max_z":20,"height":HIGH}],"groups":[]}},
              {"id":"deck","base_y":20,"layout":{"shapes":[{"id":"bridge","type":"rectangle","operation":"add","min_x":-2,"min_z":-8,"max_x":2,"max_z":8,"height":2}],"groups":[]}}]}
            """.Replace("HIGH", height.ToString()), ""","masks":[{"kind":"blocks","blocks":["air"],"side":"above"},{"kind":"height","to":20}]""");

        await Assert.That(Cobble(map).Select(at => at.Y).Distinct()).IsEquivalentTo([height - 1]);
        await Assert.That(Cobble(map).Count).IsEqualTo(Cobble(Built(Flat)).Count);
    }

    [Test]
    public async Task A_path_through_water_colours_its_bed_and_is_still_named_for_the_water_in_its_way()
    {
        var map = Built(Flat.Replace("{\"paint\"", """{"dressing":{"props":[{"kind":"fluid","id":"mere","shape":"pool","outline":{"type":"rectangle","min_x":-3,"min_z":-8,"max_x":3,"max_z":8},"shallows":1,"depth":2,"level":6}]},"paint" """));

        await Assert.That(map.World.GetBlock(0, 5, 0).Id).IsEqualTo(Blocks.StationaryWater);
        await Assert.That(Cobble(map).Where(at => at.X == 0).Select(at => at.Y).Distinct()).IsEquivalentTo([4]);
        await Assert.That(CriteriaCatalogue.Judge(new Measures.Space(map.Provenance, map.World, Surface: map.Surface, Layout: new Measures.StatedLayout([], Pieces: map.Dressing.WholeStamps)), PathCriteria.RoadStaysDry).Any(judged => !judged.Met)).IsTrue();
    }

    [Test]
    public async Task A_mask_of_a_shape_holds_on_ground_it_only_gave_its_material()
    {
        var map = Built("""
            {"paint":[WAY],"layers":[
              {"id":"ground","base_y":0,"layout":{"shapes":[
                {"id":"plate","type":"rectangle","operation":"add","min_x":-20,"min_z":-20,"max_x":20,"max_z":20,"height":6},
                {"id":"plaza","type":"rectangle","operation":"add","min_x":2,"min_z":-8,"max_x":12,"max_z":8,"height":6,"material":{"kind":"solid","id":24}}],"groups":[]}}]}
            """, ""","masks":[{"kind":"blocks","of":"plaza","not":true}]""");

        await Assert.That(Cobble(map).Max(at => at.X)).IsEqualTo(1);
        await Assert.That(map.World.GetBlock(4, 5, 0).Id).IsEqualTo(Blocks.Sandstone);
    }

    [Test]
    [Arguments("path", false)]
    [Arguments("", true)]
    public async Task Snow_leaves_a_path_bare_and_lies_on_other_paint(string label, bool snowy)
    {
        var map = Built("""
            {"paint":[WAY],"mapTheme":"cold","themes":{"cold":{"snow":{"depth":3}}},"layers":[
              {"id":"ground","base_y":0,"layout":{"shapes":[{"id":"plate","type":"rectangle","operation":"add","min_x":-20,"min_z":-20,"max_x":20,"max_z":20,"height":6}],"groups":[]}}]}
            """.Replace("WAY", Way.Replace("\"label\":\"path\",", label.Length > 0 ? "\"label\":\"path\"," : "").Replace("MASKS", "")));

        await Assert.That(map.World.GetBlock(0, 6, 9).Id).IsEqualTo(Blocks.SnowLayer);
        await Assert.That(map.World.GetBlock(0, 6, 0).Id == Blocks.SnowLayer).IsEqualTo(snowy);
    }

    [Test]
    public async Task A_path_drawn_on_one_side_is_a_path_on_the_other()
    {
        var map = Built("""
            {"paint":[WAY],"layers":[
              {"id":"ground","base_y":0,"layout":{"shapes":[{"id":"plate","type":"rectangle","operation":"add","min_x":-20,"min_z":-20,"max_x":20,"max_z":20,"height":6}],"groups":[]}}]}
            """.Replace("WAY", Way.Replace("[-6,0],[6,0]", "[-6,9],[6,9]").Replace("MASKS", "")), intent: new MapIntent { Symmetry = new Fold(FoldMode.Rot180) });

        var paths = map.Provenance.Pieces.Where(piece => piece.Id.Kind == PieceKinds.Path).Select(piece => piece.Id).ToList();
        await Assert.That(paths.Select(path => (path.Unit, path.Image))).IsEquivalentTo([("way", 0), ("way", 1)]);
        await Assert.That(Cobble(map).Count(at => at.Z < 0)).IsEqualTo(Cobble(map).Count(at => at.Z > 0));
        await Assert.That(PathRead.Of(map, "way", 1)!.Paved).IsEqualTo(PathRead.Of(map, "way", 0)!.Paved);
    }
}
