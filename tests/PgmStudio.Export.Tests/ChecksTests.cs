using PgmStudio.Geom;
using PgmStudio.Domain;
using PgmStudio.Build.Dressing;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;
using PgmStudio.World;

using PgmStudio.Tests;

namespace PgmStudio.Export.Tests;

/// <summary>The one runner: checks are found by their station and asked of what they read.</summary>
public sealed class ChecksTests
{
    private const string Layout =
        """
        {"setup":{"mirror_mode":"rot_180","center":{"cx":0,"cz":0}},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[{"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":1}],"groups":[]} }]}
        """;

    private static MapIntent Intent(bool blueSpawns) => new()
    {
        Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
        Spawns = blueSpawns
            ? [new SpawnIntent { Team = "red", Point = new Pt(-20, 1, 0) }, new SpawnIntent { Team = "blue", Point = new Pt(20, 1, 0), Yaw = 180 }]
            : [new SpawnIntent { Team = "red", Point = new Pt(-20, 1, 0) }],
        Wools = [new WoolIntent { Owner = "red", Color = "red", Spawn = new Pt(-10, 1, 10) }],
    };

    [Test]
    public async Task A_world_check_is_registered_at_its_station_and_nowhere_else()
    {
        await Assert.That(Checks.At(CheckStation.World)).Contains("WorldChecks.ObjectivesFloat");
        await Assert.That(Checks.At(CheckStation.Document)).DoesNotContain("WorldChecks.ObjectivesFloat");
    }

    [Test]
    public async Task The_document_station_asks_its_checks_in_the_order_the_findings_read_lists_them()
    {
        await Assert.That(Checks.At(CheckStation.Document)).IsEquivalentTo(new[]
        {
            "DocumentChecks.Pieces", "DocumentChecks.BoardPlay", "DocumentChecks.Rooms",
            "DocumentChecks.Measures", "DocumentChecks.Materials", "DocumentChecks.Finish",
            "TerrainThemeScope.HeldToNothing",
        }, TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task The_world_station_names_the_first_gate_that_refuses()
    {
        var gates = Checks.Each(CheckStation.World, WorldBuilder.Build(Layout, Intent(blueSpawns: true))).Select(asked => asked.Gate);
        await Assert.That(gates).IsEquivalentTo(new[] { "objective placement", "objectives do not float",
                                                "a monument has its platform", "trees stand apart", "a stroke stays out of a building",
                                                "snow lies on the ground",
                                                "bedrock lies under ground", "ground over the void is marked",
                                                "an approach wall stands in the open", "a building or a boulder stands whole",
                                                "a road ends at a place", "an underground section is enclosed in bedrock",
                                                "the bedrock of an underground section is lined and covered",
                                                "a lane under the ground has void beside it",
                                                "what floats stands above the build ceiling" },
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_built_wool_whose_capturer_has_no_spawn_room_is_complained_of_by_the_composed_map()
    {
        var raised = ComposedOf(WorldBuilder.Build(Layout, Intent(blueSpawns: false)));

        var monument = raised.Single(finding => finding.Rule == ObjectiveRules.WoolCapturers);
        await Assert.That(monument.Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(monument.Message).Contains("red wool has no monument");
    }

    [Test]
    public async Task A_built_wool_every_capturer_can_bring_home_raises_no_OB34()
    {
        var raised = ComposedOf(WorldBuilder.Build(Layout, Intent(blueSpawns: true)));
        await Assert.That(raised.Any(finding => finding.Rule == ObjectiveRules.WoolCapturers)).IsFalse();
    }

    private static TreeOutline Tree(string unit, int x, int z, int height) =>
        new(new StampId("tree", unit, 0), [.. Enumerable.Range(1, height).Select(y => (x, y, z))]);

    private static BuiltWorld Dressed(BuiltWorld built, params TreeOutline[] trees)
    {
        var record = new WorldProvenance();
        foreach (var tree in trees)
        {
            var courses = tree.Blocks.GroupBy(block => (block.X, block.Z))
                .ToDictionary(column => column.Key, column => column.Aggregate(default(CourseSet), (set, block) => set.With(block.Y)));
            record.Claim(courses.Keys, courses, tree.Owner);
        }
        record.AddStep(new BuildStep("props", BuildStepKinds.Props, (new Dictionary<(int X, int Z), (int Floor, int TopCourse)>()).Sets()));
        return built with { Dressing = built.Dressing with { Owners = [.. trees.Select(tree => tree.Owner)], Record = record } };
    }

    [Test]
    public async Task Two_trees_beside_each_other_by_a_face_are_each_named_with_where_they_meet()
    {
        var built = Dressed(WorldBuilder.Build(Layout, Intent(blueSpawns: true)), Tree("a", 5, 5, 4), Tree("b", 6, 5, 4), Tree("c", 7, 6, 4));

        var touching = Checks.Run(CheckStation.World, built).Where(finding => finding.Rule == DressingRules.TreesTouch).ToList();

        await Assert.That(touching.Count).IsEqualTo(1);
        await Assert.That(touching[0].Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(touching[0].SubjectIds).IsEquivalentTo(new[] { "a", "b" });
        await Assert.That(touching[0].Message).Contains("meet at (5, 1, 5)");
    }

    [Test]
    public async Task A_dressed_build_raises_no_trees_touching()
    {
        var layout = Layout.Replace("\"height\":1", "\"height\":8").TrimEnd()[..^1] + ",\"dressing\":{\"props\":["
            + string.Join(",", Enumerable.Range(0, 10).SelectMany(i => Enumerable.Range(0, 10).Select(j =>
                $"{{\"kind\":\"tree\",\"id\":\"t{i}-{j}\",\"x\":{-30 + 3 * i},\"z\":{-30 + 3 * j},\"seed\":{i * 10 + j}}}")))
            + "]}}";
        var built = WorldBuilder.Build(layout, Intent(blueSpawns: true));

        await Assert.That(built.Dressing.Trees).IsGreaterThan(10);
        await Assert.That(Checks.Run(CheckStation.World, built).Any(finding => finding.Rule == DressingRules.TreesTouch)).IsFalse();
    }

    /// <summary>The Xml station over the document a built board's resolved intent composes, as the export asks it.</summary>
    private static Findings ComposedOf(BuiltWorld built)
    {
        var doc = new Dictionary<string, object?>();
        IntentGenerator.Apply(doc, built.ResolvedIntent);
        return Checks.Run(CheckStation.Xml, new ComposedMap(doc, built.ResolvedIntent, Authored: true));
    }

    [Test]
    public async Task Snow_resting_on_a_tree_and_a_column_of_snow_over_two_blocks_are_each_named()
    {
        var built = WorldBuilder.Build(Layout, Intent(blueSpawns: true));
        var tree = Tree("a", 5, 5, 4);
        var top = built.Surface[(5, 5)];
        foreach (var (x, y, z) in tree.Blocks) built.World.SetBlock(x, top + y - 1, z, Minecraft.Palette.Blocks.Log, 0);
        built = Dressed(built, tree with { Blocks = [.. tree.Blocks.Select(block => (block.X, top + block.Y - 1, block.Z))] });
        built.World.SetBlock(5, top + 4, 5, Minecraft.Palette.Blocks.SnowLayer, 0);
        for (var y = 0; y < 3; y++) built.World.SetBlock(-12, built.Surface[(-12, -12)] + y, -12, Minecraft.Palette.Blocks.SnowBlock, 0);

        var snow = Checks.Run(CheckStation.World, built).Where(finding => finding.Rule == Build.Painting.TerrainThemeRules.SnowOffGround).ToList();

        await Assert.That(snow.Count).IsEqualTo(2);
        await Assert.That(snow.All(finding => finding.Severity == Severity.Complaint)).IsTrue();
        await Assert.That(snow[0].Message).Contains($"(5, {top + 4}, 5)");
        await Assert.That(snow[1].Message).Contains("(-12,");
    }

    [Test]
    public async Task A_snowy_dressed_build_lays_snow_and_raises_no_snow_off_the_ground()
    {
        var layout = Layout.Replace("\"height\":1", "\"height\":8").TrimEnd()[..^1]
            + ",\"themes\":{\"cold\":{\"snow\":{\"depth\":3}}},\"mapTheme\":\"cold\",\"dressing\":{\"props\":["
            + string.Join(",", Enumerable.Range(0, 6).Select(i => $"{{\"kind\":\"tree\",\"id\":\"t{i}\",\"x\":{-25 + 9 * i},\"z\":5,\"seed\":{i}}}"))
            + "]}}";
        var built = WorldBuilder.Build(layout, Intent(blueSpawns: true));

        var snowy = built.Surface.Count(entry =>
            built.World.GetBlock(entry.Key.X, entry.Value, entry.Key.Z).Id == Minecraft.Palette.Blocks.SnowLayer);
        await Assert.That(built.Dressing.Trees).IsGreaterThan(0);
        await Assert.That(snowy).IsGreaterThan(built.Surface.Count / 2);
        await Assert.That(Checks.Run(CheckStation.World, built).Any(finding => finding.Rule == Build.Painting.TerrainThemeRules.SnowOffGround)).IsFalse();
    }
}
