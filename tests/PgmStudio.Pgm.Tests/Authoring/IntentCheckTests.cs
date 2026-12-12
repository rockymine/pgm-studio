using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Pgm.Boards;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Tests.Authoring;

/// <summary>
/// The play-piece rules asked of the intent: a board mirrored across <c>x = 50</c> whose red spawn, wool and
/// goals are clean, and each rule made to fire by one change — once, on the authored unit, never again on the
/// image the symmetry carried.
/// </summary>
public sealed class IntentCheckTests
{
    private static readonly SymmetryIntent MirrorX = new() { Mode = "mirror_x", CenterX = 50, CenterZ = 30 };

    private static StampId Stamp(string kind, int image) => new(kind, "0", image);

    private static SpawnIntent Spawn(int image, double minX, double pointX) => new()
    {
        Id = image == 0 ? "spawn-red" : "spawn-blue", Team = image == 0 ? "red" : "blue", Stamp = Stamp("spawn", image),
        Protection = [new Rect(minX, 25, minX + 24, 35)], Point = new Pt(pointX, 12, 30),
        House = RoomHouse.Over(new Rect(minX + 2, 26, minX + 12, 34)),
    };

    private static MapIntent Clean() => new()
    {
        Symmetry = MirrorX,
        Spawns = [Spawn(0, 0, 4), Spawn(1, 76, 96)],
        Wools = [new WoolIntent { Id = "wool-lime", Color = "lime", Stamp = Stamp("wool", 0), Protection = [new Rect(20, 0, 30, 10)] }],
        Destroyables =
        [
            new DestroyableIntent { Id = "monument-1", Stamp = Stamp("destroyable", 0) },
            new DestroyableIntent { Id = "monument-2", Stamp = Stamp("destroyable", 1) },
        ],
        Structures = new StructureIntent { IronCubes = [new IronCube(4, 26, true, Stamp("ironcube", 0), "iron-1")] },
    };

    private static IEnumerable<string> Rules(Findings findings) => findings.Select(finding => finding.Rule);

    [Test]
    public async Task A_clean_board_breaks_nothing()
    {
        await Assert.That(IntentCheck.Check(Clean())).IsEmpty();
    }

    [Test]
    public async Task An_empty_map_has_no_spawn_and_no_objective()
    {
        var found = IntentCheck.Check(new MapIntent());

        await Assert.That(Rules(found)).IsEquivalentTo(new[] { ExportRules.NoSpawn, ObjectiveRules.NoObjective });
        await Assert.That(found.Single(finding => finding.Rule == ObjectiveRules.NoObjective).Severity).IsEqualTo(Severity.Complaint);
    }

    [Test]
    public async Task A_goal_the_map_cannot_build_is_named_once_on_its_authored_image()
    {
        var bad = new DestroyableIntent { Style = "spire", Float = ObjectiveDefaults.MaxFloat + 1 };
        var core = new CoreIntent { Lava = ObjectiveDefaults.MaxCoreLava + 1, LavaHeight = ObjectiveDefaults.MinCoreLavaHeight - 1 };
        var intent = Clean() with
        {
            Destroyables = [bad with { Id = "monument-1", Stamp = Stamp("destroyable", 0) }, bad with { Id = "monument-2", Stamp = Stamp("destroyable", 1) }],
            Cores = [core with { Id = "core-1", Stamp = Stamp("core", 0) }, core with { Id = "core-2", Stamp = Stamp("core", 1) }],
            Wools = [Clean().Wools![0] with { Color = "teal" }],
        };

        var found = IntentCheck.Check(intent);

        await Assert.That(Rules(found)).IsEquivalentTo(new[]
        {
            ObjectiveRules.UnknownColor, ObjectiveRules.UnknownStyle, ObjectiveRules.FloatCap, ObjectiveRules.Casing, ObjectiveRules.Casing,
        });
        await Assert.That(found.SelectMany(finding => finding.Subjects ?? [])).DoesNotContain("monument-2");
    }

    [Test]
    public async Task A_laid_monument_stands_on_its_stated_box_and_is_refused_without_one()
    {
        MapIntent Laid(BlockBox? box) => Clean() with
        {
            Destroyables = [new DestroyableIntent { Id = "seal-1", Stamp = Stamp("destroyable", 0), Style = DestroyableStyles.Laid, Box = box }],
        };

        await Assert.That(IntentCheck.Check(Laid(new BlockBox(0, 5, 0, 4, 8, 4)))).IsEmpty();
        var refused = IntentCheck.Check(Laid(null)).Single();
        await Assert.That(refused.Rule).IsEqualTo(ObjectiveRules.LaidWithoutBox);
        await Assert.That(refused.Message).IsEqualTo("monument 'seal-1' is laid and states no box");
    }

    [Test]
    public async Task The_laid_seal_the_destroyables_document_shows_reads_as_laid_with_its_box()
    {
        const string stated = """
            { "id": "red-seal", "owner": "red", "name": "Red Seal", "style": "laid", "materials": "end stone",
              "seal": true, "box": { "minX": -60, "minY": 14, "minZ": -8, "maxX": -50, "maxY": 20, "maxZ": 8 } }
            """;
        var goal = System.Text.Json.JsonSerializer.Deserialize<DestroyableIntent>(stated,
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;

        await Assert.That(goal.Laid && goal.Seal).IsTrue();
        await Assert.That(goal.Box).IsEqualTo(new BlockBox(-60, 14, -8, -50, 20, 8));
        await Assert.That(goal.Seated().Anchor).IsEqualTo(new Pt(-55, 14, 0));
    }

    /// <summary>The cap is what a goal may float, so a goal at it stands, and one block more is refused for
    /// a monument and a core alike.</summary>
    [Test]
    public async Task A_goal_floats_up_to_the_cap_and_no_further()
    {
        MapIntent Floating(int blocks) => Clean() with
        {
            Destroyables = [new DestroyableIntent { Id = "monument-1", Stamp = Stamp("destroyable", 0), Float = blocks }],
            Cores = [new CoreIntent { Id = "core-1", Stamp = Stamp("core", 0), Float = blocks }],
        };

        await Assert.That(Rules(IntentCheck.Check(Floating(ObjectiveDefaults.MaxFloat)))).DoesNotContain(ObjectiveRules.FloatCap);
        var over = IntentCheck.Check(Floating(ObjectiveDefaults.MaxFloat + 1));
        await Assert.That(over.Where(finding => finding.Rule == ObjectiveRules.FloatCap).SelectMany(finding => finding.Subjects ?? []))
            .IsEquivalentTo(new[] { "monument-1", "core-1" });
    }

    [Test]
    public async Task Monuments_and_cores_take_two_teams()
    {
        var four = Clean() with { Symmetry = new SymmetryIntent { Mode = "rot_90", CenterX = 50, CenterZ = 30 } };

        await Assert.That(Rules(IntentCheck.Check(four))).Contains(ObjectiveRules.TwoTeamOnly);
        await Assert.That(Rules(IntentCheck.Check(Clean()))).DoesNotContain(ObjectiveRules.TwoTeamOnly);
        await Assert.That(Rules(IntentCheck.Check(four with { Teams = [new TeamDef { Id = "red" }, new TeamDef { Id = "blue" }] })))
            .DoesNotContain(ObjectiveRules.TwoTeamOnly).Because("the teams the map states are what PGM counts");
    }

    [Test]
    public async Task Iron_whose_cube_leaves_every_spawn_region_is_complained_of()
    {
        var stray = Clean() with { Structures = new StructureIntent { IronCubes = [new IronCube(22, 26, false, Stamp("ironcube", 0), "iron-1")] } };

        var found = IntentCheck.Check(stray).Single();

        await Assert.That(found.Rule).IsEqualTo(LayoutRules.IronInSpawn);
        await Assert.That(found.Severity).IsEqualTo(Severity.Complaint);
    }

    [Test]
    public async Task A_spawn_in_the_half_of_its_region_nearer_the_centre_is_complained_of()
    {
        var forward = Clean() with { Spawns = [Spawn(0, 0, 20), Spawn(1, 76, 80)] };

        await Assert.That(Rules(IntentCheck.Check(forward))).IsEquivalentTo(new[] { LayoutRules.SpawnAtBack });
        await Assert.That(Rules(IntentCheck.Check(forward with { Symmetry = null }))).DoesNotContain(LayoutRules.SpawnAtBack)
            .Because("a board with no symmetry has no centre for a spawn to stand behind");
        await Assert.That(Rules(IntentCheck.Check(forward with { Symmetry = null }, MirrorX))).Contains(LayoutRules.SpawnAtBack)
            .Because("the sketch's symmetry stands in for one the intent does not state");
    }

    [Test]
    public async Task A_room_over_its_caps_is_complained_of()
    {
        var red = Spawn(0, 0, 4);
        var wide = red with
        {
            Protection = [new Rect(0, 20, 31, 40)],
            House = new RoomHouse { Wings = [.. red.House!.Wings, .. RoomHouse.Over(new Rect(12, 26, 23, 30)).Wings] },
        };

        var found = IntentCheck.Check(Clean() with { Spawns = [wide, Spawn(1, 76, 96)] });

        await Assert.That(Rules(found)).IsEquivalentTo(new[] { LayoutRules.BuildingFootprint, LayoutRules.RoomRegionSize });
    }
}
