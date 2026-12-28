using PgmStudio.Build.Builder;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Export.Tests;

/// <summary>What a paint rule lays into the air, on a map where everything else stands.</summary>
public sealed class GrowingRuleTests
{
    private const int Sand = 12, Plant = 31, Cactus = 81, Tall = 175;

    private const string InAir = """{"kind":"blocks","blocks":["air"]}""";
    private const string OnGrass = """{"kind":"blocks","blocks":["grass block"],"side":"below"}""";
    private const string OnSand = """{"kind":"blocks","blocks":["sand"],"side":"below"}""";

    private const string Map = """
        {SETUP"layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
           {"id":"plate","type":"rectangle","operation":"add","min_x":-20,"min_z":-20,"max_x":20,"max_z":20,"height":10}],"groups":[]}}DECK],
         "paint":[{"id":"grass","material":{"kind":"solid","id":2}},
                  {"id":"beach","material":{"kind":"solid","id":12},"outline":{"type":"rectangle","min_x":0,"min_z":-20,"max_x":20,"max_z":20}},RULES],
         "dressing":{"props":[PROPS],"styles":{"cube":{"kind":"recipe","label":"object","parts":[{"name":"trunk","blocks":[[0,0,0,17,0],[0,1,0,17,0],[0,2,0,17,0]]}]}},"placement":[LINES]}}
        """;

    private static string Rule(string id, string material, params string[] masks) =>
        $$"""{"id":"{{id}}","material":{{material}},"masks":[{{string.Join(',', masks)}}]}""";

    private static string Solid(int id, int data = 0) => $$"""{"kind":"solid","id":{{id}},"data":{{data}}}""";

    private static BuiltWorld Built(string rules, string props = "", string deck = "", string lines = "", string setup = "") =>
        BuiltWorlds.Of(Map.Replace("RULES", rules).Replace("PROPS", props).Replace("DECK", deck).Replace("LINES", lines).Replace("SETUP", setup), new MapIntent(), pastRefusals: true);

    private static List<BlockPlace> Blocks(BuiltWorld map, int id) =>
        [.. from x in Enumerable.Range(-24, 48) from z in Enumerable.Range(-24, 48) from y in Enumerable.Range(0, 40)
            where map.World.GetBlock(x, y, z).Id == id select new BlockPlace(x, y, z)];

    [Test]
    public async Task A_fern_stands_on_grass_and_belongs_to_a_piece_of_its_rule()
    {
        var map = Built(Rule("ferns", Solid(Plant, 2), InAir, OnGrass));
        var ferns = Blocks(map, Plant);

        await Assert.That(ferns.Count).IsEqualTo(20 * 40);
        await Assert.That(ferns.All(at => at.Y == 10 && at.X < 0)).IsTrue();
        await Assert.That(map.Provenance.BlockAt(-5, 10, 5)!.Value.Piece).IsEqualTo(new PieceId(PieceKinds.Flora, "ferns", 0));
        await Assert.That(map.Dressing.Plants).IsEqualTo(ferns.Count);
    }

    [Test]
    public async Task A_fern_on_sand_is_left_out_and_counted()
    {
        var map = Built(Rule("ferns", Solid(Plant, 2), InAir, OnSand));
        var said = map.Dressing.Declines.Single(finding => finding.Rule == DressingRules.PlantStands);

        await Assert.That(Blocks(map, Plant)).IsEmpty();
        await Assert.That(said.Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(said.Message).Contains("800 of 800 blocks");
    }

    [Test]
    public async Task A_rule_whose_masks_hold_nowhere_is_reported()
    {
        var said = Built(Rule("ferns", Solid(Plant, 2), InAir, """{"kind":"blocks","blocks":["mycelium"],"side":"below"}""")).Dressing.Declines.Single(finding => finding.Rule == SketchRules.DrawsNothing);

        await Assert.That(said.Severity).IsNull();
        await Assert.That(said.Subjects!).IsEquivalentTo(["ferns"]);
    }

    [Test]
    public async Task A_rule_on_a_map_without_ground_is_reported()
    {
        var map = BuiltWorlds.Of("""{"layers":[{"id":"ground","layout":{"shapes":[],"groups":[]}}],"paint":[RULE]}""".Replace("RULE", Rule("ferns", Solid(Plant, 2), InAir, OnGrass)), new MapIntent(), pastRefusals: true);

        await Assert.That(map.Dressing.Declines.Select(finding => finding.Rule)).Contains(SketchRules.DrawsNothing);
    }

    [Test]
    public async Task Inside_a_house_nothing_is_laid_and_nothing_counted()
    {
        const string house = """{"kind":"house","id":"mill","wings":[{"points":[[-16,-10],[-6,0]]}]}""";
        const string onFloor = """{"kind":"blocks","of":"mill","parts":["floor"],"side":"below"}""";
        var map = Built(Rule("rug", Solid(171), InAir, onFloor), props: house);
        var said = map.Dressing.Declines.Where(finding => finding.Subjects?.Contains("rug") == true).Select(finding => finding.Rule ?? "");

        await Assert.That(map.World.GetBlock(-11, 9, -5).Id).IsNotEqualTo(0);
        await Assert.That(Blocks(map, 171)).IsEmpty();
        await Assert.That(said).IsEquivalentTo([SketchRules.DrawsNothing]);
    }

    [Test]
    [Arguments(2, null)]
    [Arguments(5, Severity.Complaint)]
    public async Task A_few_blocks_left_out_are_a_report_and_more_than_a_tenth_a_complaint(int sandy, Severity? verdict)
    {
        const string any = """{"kind":"blocks","blocks":["grass block","sand"],"side":"below"}""";
        var rule = Rule("ferns", Solid(Plant, 2), InAir, any).TrimEnd('}') + $$$""" ,"outline":{"type":"rectangle","min_x":-20,"min_z":-20,"max_x":{{{sandy}}},"max_z":20}}""";

        await Assert.That(Built(rule).Dressing.Declines.Single(finding => finding.Rule == DressingRules.PlantStands).Severity).IsEqualTo(verdict);
    }

    [Test]
    public async Task A_tall_plant_is_laid_whole_or_not_at_all()
    {
        const string deck = """,{"id":"deck","base_y":11,"layout":{"shapes":[{"id":"d","type":"rectangle","operation":"add","min_x":-12,"min_z":-12,"max_x":-6,"max_z":-6,"height":1}],"groups":[]}}""";
        const string low = """{"kind":"height","to":10}""";
        var map = Built(Rule("tall", Solid(Tall, 2), InAir, OnGrass, low), deck: deck);
        var halves = Blocks(map, Tall);

        await Assert.That(halves.Where(at => at.X is >= -12 and < -6 && at.Z is >= -12 and < -6)).IsEmpty();
        await Assert.That(halves.Count(at => at.Y == 10)).IsEqualTo(20 * 40 - 36);
        await Assert.That(halves.Count(at => at.Y == 11 && map.World.GetBlock(at.X, 11, at.Z).Data == 8)).IsEqualTo(20 * 40 - 36);
    }

    [Test]
    public async Task Grass_comes_no_nearer_to_a_trunk_than_its_mask_says()
    {
        const string oak = """{"kind":"recipe","id":"post","style":"cube","x":-10,"z":0}""";
        const string clear = """{"kind":"blocks","of":"post","side":"beside","within":3,"not":true}""";
        var map = Built(Rule("tufts", Solid(Plant, 1), InAir, OnGrass, clear), props: oak);
        var trunk = Blocks(map, 17).Where(at => at.Y == 10).ToList();
        var nearest = Blocks(map, Plant).Min(at => trunk.Min(post => Math.Sqrt(Math.Pow(at.X - post.X, 2) + Math.Pow(at.Z - post.Z, 2))));

        await Assert.That(trunk).IsNotEmpty();
        await Assert.That(nearest).IsGreaterThan(3).And.IsLessThan(3.5);
    }

    [Test]
    public async Task The_copies_of_a_map_get_the_same_plants()
    {
        const string setup = """
            "setup":{"symmetry":{"mode":"rot_180","center":{"cx":0,"cz":0}}},
            """;
        var map = Built(Rule("tufts", Solid(Plant, 1), InAir, """{"kind":"blocks","blocks":["grass block","dirt"],"side":"below"}""", """{"kind":"cell","to":0.3}"""), setup: setup);
        var plants = Blocks(map, Plant).ToHashSet();

        await Assert.That(plants.Count).IsGreaterThan(50);
        await Assert.That(plants.All(at => map.World.GetBlock(-1 - at.X, at.Y, -1 - at.Z).Id is Plant || map.World.GetBlock(-1 - at.X, at.Y - 1, -1 - at.Z).Id == Sand)).IsTrue();
    }

    [Test]
    public async Task Two_draws_without_a_seed_each_cover_their_share()
    {
        const string half = """{"kind":"cell","to":0.5}""";
        var one = Blocks(Built(Rule("one", Solid(Plant, 1), InAir, OnGrass, half)), Plant).ToHashSet();
        var both = Blocks(Built(Rule("one", Solid(Plant, 1), InAir, OnGrass, half) + "," + Rule("two", Solid(37), InAir, OnGrass, half)), 37);

        await Assert.That(one.Count / 800.0).IsBetween(0.45, 0.55);
        await Assert.That(both.Count / (800.0 - one.Count)).IsBetween(0.45, 0.55);
    }

    [Test]
    public async Task A_cactus_grows_on_the_cactus_of_an_earlier_rule_and_none_touch()
    {
        const string few = """{"kind":"cell","to":0.4}""";
        var map = Built(Rule("low", Solid(Cactus), InAir, OnSand, few) + "," + Rule("high", Solid(Cactus), InAir, """{"kind":"blocks","of":"low","side":"below"}"""));
        var cacti = Blocks(map, Cactus).ToHashSet();
        var low = cacti.Where(at => at.Y == 10).ToList();

        await Assert.That(low.Count).IsGreaterThan(50);
        await Assert.That(cacti.Count(at => at.Y == 11)).IsEqualTo(low.Count);
        await Assert.That(cacti.Any(at => cacti.Contains(at with { X = at.X + 1 }) || cacti.Contains(at with { Z = at.Z + 1 }))).IsFalse();
    }

    [Test]
    public async Task A_rule_hangs_blocks_under_a_deck_where_its_mask_looks_up()
    {
        const string deck = """,{"id":"deck","base_y":16,"layout":{"shapes":[{"id":"d","type":"rectangle","operation":"add","min_x":-12,"min_z":-12,"max_x":-6,"max_z":-6,"height":1}],"groups":[]}}""";
        var map = Built(Rule("webs", Solid(30), InAir, """{"kind":"blocks","of":"d","side":"above"}"""), deck: deck);

        await Assert.That(Blocks(map, 30)).IsEquivalentTo(ColumnRect.FromSize(-12, -12, 6, 6).Cells().Select(cell => new BlockPlace(cell.X, 15, cell.Z)));
    }

    [Test]
    public async Task A_placement_line_is_asked_at_the_height_of_the_plant()
    {
        const string line = """{"id":"high only","for":["tufts"],"masks":[{"kind":"height","from":12}]}""";
        const string step = """,{"id":"deck","base_y":10,"layout":{"shapes":[{"id":"d","type":"rectangle","operation":"add","min_x":-12,"min_z":-12,"max_x":-6,"max_z":-6,"height":6}],"groups":[]}}""";
        var map = Built(Rule("tufts", Solid(Plant, 1), InAir, OnGrass), deck: step, lines: line);
        var barred = Built(Rule("tufts", Solid(Plant, 1), InAir, OnGrass), lines: line);

        await Assert.That(Blocks(map, Plant).Select(at => at.Y).Distinct()).IsEquivalentTo([16]);
        await Assert.That(barred.Dressing.Declines.Single(finding => finding.Rule == DressingRules.PlacementLine).Name).IsEqualTo("high only");
    }

    [Test]
    public async Task Ground_after_a_plant_rule_is_painted_before_it_and_a_path_may_follow()
    {
        const string gravel = """{"id":"road","label":"path","material":{"kind":"solid","id":13},"outline":{"type":"rectangle","min_x":-10,"min_z":-20,"max_x":-6,"max_z":20}}""";
        var map = Built(Rule("tufts", Solid(Plant, 1), InAir, OnGrass) + "," + gravel);

        await Assert.That(Blocks(map, Plant).Count).IsEqualTo(16 * 40);
    }
}
