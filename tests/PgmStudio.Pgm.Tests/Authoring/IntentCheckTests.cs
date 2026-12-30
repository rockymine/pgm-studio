using PgmStudio.Tests;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Pgm.Tests.Authoring;

/// <summary>
/// The play-piece rules asked of the intent: a board mirrored across <c>x = 50</c> whose red spawn, wool and
/// goals are clean, and each rule made to fire by one change — once, on the authored unit, never again on the
/// image the symmetry carried.
/// </summary>
public sealed class IntentCheckTests
{
    private static readonly Fold MirrorX = new(FoldMode.MirrorX, 50, 30);

    private static PieceId Stamp(string kind, int image) => new(kind, "0", image);

    private static SpawnIntent Spawn(int image, double minX, double pointX) => new()
    {
        Id = image == 0 ? "spawn-red" : "spawn-blue", Team = image == 0 ? "red" : "blue", Stamp = Stamp("spawn", image),
        Protection = [new Rectangle(minX, 25, minX + 24, 35)], X = pointX, Z = 30, Height = new Height.Absolute(12),
        House = RoomHouse.Over(new Rectangle(minX + 2, 26, minX + 12, 34)),
    };

    private static MapIntent Clean() => new()
    {
        Symmetry = MirrorX,
        Spawns = [Spawn(0, 0, 4), Spawn(1, 76, 96)],
        Wools = [new WoolIntent { Id = "wool-lime", Color = "lime", Stamp = Stamp(PieceKinds.WoolRoom, 0), Protection = [new Rectangle(20, 0, 30, 10)] }],
        Destroyables =
        [
            new DestroyableIntent { Id = "monument-1", Stamp = Stamp("destroyable", 0) },
            new DestroyableIntent { Id = "monument-2", Stamp = Stamp("destroyable", 1) },
        ],
        IronCubes = [new IronCube(4, 26, true, Stamp(PieceKinds.IronCube, 0), "iron-1")],
    };

    private static Findings Checked(MapIntent intent) => new([.. IntentCheck.Check(intent), .. StatedPieces.Check(intent)]);

    private static IEnumerable<string> Rules(Findings findings) => findings.Select(finding => finding.Key);

    [Test]
    public async Task A_clean_board_breaks_nothing()
    {
        await Assert.That(Checked(Clean())).IsEmpty();
    }

    [Test]
    public async Task An_empty_map_has_no_spawn_and_no_objective()
    {
        var found = Checked(new MapIntent());

        await Assert.That(Rules(found)).IsEquivalentTo(new[] { ExportRules.NoSpawn, ObjectiveRules.NoObjective });
        await Assert.That(found.Single(finding => finding.Rule == ObjectiveRules.NoObjective).Severity).IsEqualTo(Severity.Complaint);
    }

    [Test]
    public async Task A_flag_or_a_score_box_is_an_objective()
    {
        var flagged = Checked(new MapIntent { Flags = [new FlagIntent { Team = "red" }] });
        var scored = Checked(new MapIntent { ScoreBoxes = [new ScoreBoxIntent { Team = "red" }] });

        await Assert.That(Rules(flagged)).DoesNotContain(ObjectiveRules.NoObjective);
        await Assert.That(Rules(scored)).DoesNotContain(ObjectiveRules.NoObjective);
    }

    [Test]
    public async Task A_goal_the_map_cannot_build_is_named_once_on_its_authored_image()
    {
        var bad = new DestroyableIntent { Height = new Height.Area(ObjectiveDefaults.MaxOver + 1) };
        var core = new CoreIntent { Shape = TestBoard.Cored(ObjectiveDefaults.MaxCoreLava + 1, ObjectiveDefaults.MinCoreLavaHeight - 1) };
        var intent = Clean() with
        {
            Destroyables = [bad with { Id = "monument-1", Stamp = Stamp("destroyable", 0) }, bad with { Id = "monument-2", Stamp = Stamp("destroyable", 1) }],
            Cores = [core with { Id = "core-1", Stamp = Stamp("core", 0) }, core with { Id = "core-2", Stamp = Stamp("core", 1) }],
            Wools = [Clean().Wools![0] with { Color = "teal" }],
        };

        var found = Checked(intent);

        await Assert.That(Rules(found)).IsEquivalentTo(new[]
        {
            ObjectiveRules.UnknownColor, ObjectiveRules.FloatCap, ObjectiveRules.Casing, ObjectiveRules.Casing,
        });
        await Assert.That(found.SelectMany(finding => finding.Subjects ?? [])).DoesNotContain("monument-2");
    }

    private static Findings OneGoal(DestroyableIntent goal) => Checked(Clean() with
    {
        Destroyables = [goal with { Id = "seal-1", Stamp = Stamp("destroyable", 0) }],
    });

    [Test]
    public async Task A_monument_larger_than_4_on_a_side_stands_only_as_a_seal()
    {
        var block = new DestroyableIntent { Recipe = "block", Materials = "end stone", Shape = Solid(10, 11, 6), Height = new Height.Absolute(5) };

        await Assert.That(OneGoal(block with { Seal = true })).IsEmpty();
        var refused = OneGoal(block).Single();
        await Assert.That(refused.Rule).IsEqualTo(ObjectiveRules.LargerThanThePresets);
        await Assert.That(refused.Subjects!).IsEquivalentTo(new[] { "seal-1" });
        await Assert.That(refused.Message).Contains("11 blocks on its longest side, at most 4");
        await Assert.That(OneGoal(block with { Shape = Solid(4, 4, 4) })).IsEmpty();
    }

    [Test]
    public async Task Each_library_recipe_is_its_size()
    {
        foreach (var (recipe, size) in new (string, BlockSize)[]
        {
            ("pillar-1", new(1, 1, 1)), ("pillar-2", new(1, 2, 1)), ("pillar-3", new(1, 3, 1)),
            ("cube-3", new(3, 3, 3)), ("cube-4", new(4, 4, 4)),
        })
            await Assert.That(new DestroyableIntent { Recipe = recipe }.Extent).IsEqualTo(size);
    }

    private static GoalRecipe Solid(int width, int height, int depth) => new([
        new StatedPart("body", [.. ColumnRect.FromSize(0, 0, width, depth).Box(0, height - 1).Blocks()
            .Select(at => new[] { at.X, at.Y, at.Z, 121, 0 })]),
    ]);

    [Test]
    public async Task The_grounded_seal_the_destroyables_document_shows_reads_as_stated()
    {
        const string stated = """
            { "id": "red-seal", "owner": "red", "name": "Red Seal", "recipe": "seal", "materials": "end stone",
              "seal": true, "height": { "at": 14 },
              "x": -55, "z": 0 }
            """;
        var goal = System.Text.Json.JsonSerializer.Deserialize<DestroyableIntent>(stated,
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;

        await Assert.That(goal.Seal && goal.Height is Height.Absolute).IsTrue();
        await Assert.That(goal.Recipe).IsEqualTo("seal");
        await Assert.That(OneGoal(goal with { Shape = Solid(10, 11, 6) })).IsEmpty();
    }

    /// <summary>The cap is what a goal may float, so a goal at it stands, and one block more is refused for
    /// a monument and a core alike.</summary>
    [Test]
    public async Task A_goal_floats_up_to_the_cap_and_no_further()
    {
        MapIntent Floating(int blocks) => Clean() with
        {
            Destroyables = [new DestroyableIntent { Id = "monument-1", Stamp = Stamp("destroyable", 0), Height = new Height.Area(blocks) }],
            Cores = [new CoreIntent { Id = "core-1", Recipe = "core-5", Stamp = Stamp("core", 0), Height = new Height.Area(blocks) }],
        };

        await Assert.That(Rules(Checked(Floating(ObjectiveDefaults.MaxOver)))).DoesNotContain(ObjectiveRules.FloatCap);
        var over = Checked(Floating(ObjectiveDefaults.MaxOver + 1));
        await Assert.That(over.Where(finding => finding.Rule == ObjectiveRules.FloatCap).SelectMany(finding => finding.Subjects ?? []))
            .IsEquivalentTo(new[] { "monument-1", "core-1" });
    }

    [Test]
    public async Task Monuments_and_cores_take_two_teams()
    {
        var four = Clean() with { Symmetry = new Fold(FoldMode.Rot90, 50, 30) };

        await Assert.That(Rules(Checked(four))).Contains(ObjectiveRules.TwoTeamOnly);
        await Assert.That(Rules(Checked(Clean()))).DoesNotContain(ObjectiveRules.TwoTeamOnly);
        await Assert.That(Rules(Checked(four with { Teams = [new TeamDef { Id = "red" }, new TeamDef { Id = "blue" }] })))
            .DoesNotContain(ObjectiveRules.TwoTeamOnly).Because("the teams the map states are what PGM counts");
    }

    [Test]
    public async Task An_approach_wall_on_a_map_with_no_wool_is_complained_of()
    {
        var walled = Clean() with { Walls = [new WallStructure([[14, 20], [22, 20]], 17, Stamp(PieceKinds.Wall, 0), "wall-1")] };

        await Assert.That(Rules(Checked(walled))).DoesNotContain(LayoutRules.WallWithoutWool);
        var found = Checked(walled with { Wools = [] }).Single(finding => finding.Rule == LayoutRules.WallWithoutWool);
        await Assert.That(found.Severity).IsEqualTo(Severity.Complaint);
    }

    [Test]
    public async Task A_spawn_in_the_half_of_its_region_nearer_the_centre_is_complained_of()
    {
        var forward = Clean() with { Spawns = [Spawn(0, 0, 20), Spawn(1, 76, 80)] };

        await Assert.That(Rules(Checked(forward))).IsEquivalentTo(new[] { LayoutRules.SpawnAtBack });
        await Assert.That(Rules(Checked(forward with { Symmetry = null }))).DoesNotContain(LayoutRules.SpawnAtBack)
            .Because("a board with no symmetry has no centre for a spawn to stand behind");
    }

    [Test]
    public async Task A_room_over_its_caps_is_complained_of()
    {
        var red = Spawn(0, 0, 4);
        var wide = red with
        {
            Protection = [new Rectangle(0, 20, 31, 40)],
            House = new RoomHouse { Wings = [.. red.House!.Wings, .. RoomHouse.Over(new Rectangle(12, 26, 23, 30)).Wings] },
        };

        var found = Checked(Clean() with { Spawns = [wide, Spawn(1, 76, 96)] });

        await Assert.That(Rules(found)).IsEquivalentTo(new[] { LayoutRules.BuildingFootprint, LayoutRules.RoomRegionSize });
    }
}
