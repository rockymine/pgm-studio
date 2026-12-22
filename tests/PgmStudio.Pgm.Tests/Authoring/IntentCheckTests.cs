using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Composition.Boards;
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
        Protection = [new Rectangle(minX, 25, minX + 24, 35)], Point = new Pt(pointX, 12, 30),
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
        Structures = new StructureIntent { IronCubes = [new IronCube(4, 26, true, Stamp(PieceKinds.IronCube, 0), "iron-1")] },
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
    public async Task A_flag_or_a_score_box_is_an_objective()
    {
        var flagged = IntentCheck.Check(new MapIntent { Flags = [new FlagIntent { Team = "red" }] });
        var scored = IntentCheck.Check(new MapIntent { ScoreBoxes = [new ScoreBoxIntent { Team = "red" }] });

        await Assert.That(Rules(flagged)).DoesNotContain(ObjectiveRules.NoObjective);
        await Assert.That(Rules(scored)).DoesNotContain(ObjectiveRules.NoObjective);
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

    private static Findings OneGoal(DestroyableIntent goal) => IntentCheck.Check(Clean() with
    {
        Destroyables = [goal with { Id = "seal-1", Stamp = Stamp("destroyable", 0) }],
    });

    [Test]
    public async Task A_monument_larger_than_every_preset_stands_only_as_a_seal()
    {
        var block = new DestroyableIntent { Style = "block", Materials = "end stone", Size = new BlockSize(10, 11, 6), Grounded = true };

        await Assert.That(OneGoal(block with { Seal = true })).IsEmpty();
        var refused = OneGoal(block).Single();
        await Assert.That(refused.Rule).IsEqualTo(ObjectiveRules.LargerThanThePresets);
        await Assert.That(refused.Message).IsEqualTo(
            "monument 'seal-1' is 10 by 11 by 6, more than 4 blocks along a side, and is not a seal");
        await Assert.That(OneGoal(block with { Size = new BlockSize(4, 4, 4) })).IsEmpty();
    }

    /// <summary>The cap is on the size a monument resolves to, whatever its preset.</summary>
    [Test]
    [Arguments("pillar-3", 1, 5, 1)]
    [Arguments("cube-4", 6, 6, 6)]
    [Arguments("cube-3", 3, 3, 5)]
    public async Task A_preset_stated_larger_than_4_on_a_side_stands_only_as_a_seal(string style, int width, int height, int depth)
    {
        var goal = new DestroyableIntent { Style = style, Materials = "end stone", Size = new BlockSize(width, height, depth) };

        await Assert.That(Rules(OneGoal(goal))).IsEquivalentTo(new[] { ObjectiveRules.LargerThanThePresets });
        await Assert.That(OneGoal(goal with { Seal = true })).IsEmpty();
    }

    [Test]
    public async Task A_block_states_its_size_and_every_stated_size_has_a_side_of_1_block()
    {
        await Assert.That(OneGoal(new DestroyableIntent { Style = "block" }).Single().Message)
            .IsEqualTo("monument 'seal-1' is a block and states no size");
        await Assert.That(Rules(OneGoal(new DestroyableIntent { Style = "block", Size = new BlockSize(3, 0, 3) })))
            .IsEquivalentTo(new[] { ObjectiveRules.SizeWithoutSide });
        await Assert.That(OneGoal(new DestroyableIntent { Style = "pillar-2", Size = new BlockSize(1, 0, 1) }).Single().Message)
            .IsEqualTo("monument 'seal-1' is 1 by 0 by 1, with a side under 1 block");
        await Assert.That(OneGoal(new DestroyableIntent { Style = "cube-3", Size = new BlockSize(3, 4, 3) })).IsEmpty();
    }

    [Test]
    public async Task Each_preset_resolves_to_its_size_and_its_core()
    {
        var presets = new (string Style, BlockSize Size, BlockSize? Core)[]
        {
            ("pillar-1", new(1, 1, 1), null), ("pillar-2", new(1, 2, 1), null), ("pillar-3", new(1, 3, 1), null),
            ("cube-3", new(3, 3, 3), new BlockSize(1, 1, 1)), ("cube-4", new(4, 4, 4), new BlockSize(2, 2, 2)),
        };
        foreach (var (style, size, core) in presets)
        {
            var goal = new DestroyableIntent { Style = style };
            await Assert.That(goal.Extent).IsEqualTo(size);
            await Assert.That(goal.BedrockCore).IsEqualTo(core);
        }
        var stated = new DestroyableIntent { Style = "pillar-3", Size = new BlockSize(1, 2, 1) };
        await Assert.That(stated.Extent).IsEqualTo(new BlockSize(1, 2, 1));
        await Assert.That(new DestroyableIntent { Style = "cube-4", Core = new BlockSize(0, 0, 0) }.BedrockCore).IsNull();
    }

    [Test]
    public async Task A_core_touching_the_monuments_face_is_complained_of_and_one_filling_it_refused()
    {
        var refused = OneGoal(new DestroyableIntent { Style = "cube-4", Materials = "end stone", Core = new BlockSize(3, 2, 2) }).Single();
        await Assert.That((refused.Rule, refused.Refuses)).IsEqualTo((ObjectiveRules.CoreOnTheFace, false));
        await Assert.That(refused.Message).IsEqualTo(
            "monument 'seal-1' is 4 by 4 by 4 around a bedrock core of 3 by 2 by 2, which touches its face");
        await Assert.That(Rules(OneGoal(new DestroyableIntent { Style = "cube-3", Size = new BlockSize(2, 2, 2) })))
            .IsEquivalentTo(new[] { ObjectiveRules.CoreOnTheFace });
        await Assert.That(OneGoal(new DestroyableIntent { Style = "cube-3", Size = new BlockSize(1, 1, 1) })
            .Single(finding => finding.Rule == ObjectiveRules.CoreOnTheFace).Refuses).IsTrue();
        await Assert.That(OneGoal(new DestroyableIntent { Style = "cube-3", Size = new BlockSize(2, 2, 2), Core = new BlockSize(0, 0, 0) }))
            .IsEmpty();
    }

    [Test]
    public async Task A_plus_section_column_is_an_unknown_form()
    {
        await Assert.That(Rules(OneGoal(new DestroyableIntent { Style = "column-plus" })))
            .IsEquivalentTo(new[] { ObjectiveRules.UnknownStyle });
    }

    [Test]
    public async Task The_grounded_seal_the_destroyables_document_shows_reads_as_stated()
    {
        const string stated = """
            { "id": "red-seal", "owner": "red", "name": "Red Seal", "style": "block", "materials": "end stone",
              "seal": true, "grounded": true, "size": { "width": 10, "height": 11, "depth": 6 },
              "anchor": { "x": -55, "y": 14, "z": 0 } }
            """;
        var goal = System.Text.Json.JsonSerializer.Deserialize<DestroyableIntent>(stated,
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;

        await Assert.That(goal.Seal && goal.Grounded).IsTrue();
        await Assert.That(goal.Size).IsEqualTo(new BlockSize(10, 11, 6));
        await Assert.That(goal.Extent).IsEqualTo(new BlockSize(10, 11, 6));
        await Assert.That(goal.BedrockCore).IsNull();
        await Assert.That(OneGoal(goal)).IsEmpty();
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
        var four = Clean() with { Symmetry = new Fold(FoldMode.Rot90, 50, 30) };

        await Assert.That(Rules(IntentCheck.Check(four))).Contains(ObjectiveRules.TwoTeamOnly);
        await Assert.That(Rules(IntentCheck.Check(Clean()))).DoesNotContain(ObjectiveRules.TwoTeamOnly);
        await Assert.That(Rules(IntentCheck.Check(four with { Teams = [new TeamDef { Id = "red" }, new TeamDef { Id = "blue" }] })))
            .DoesNotContain(ObjectiveRules.TwoTeamOnly).Because("the teams the map states are what PGM counts");
    }

    [Test]
    public async Task Iron_whose_cube_leaves_every_spawn_region_is_complained_of()
    {
        var stray = Clean() with { Structures = new StructureIntent { IronCubes = [new IronCube(22, 26, false, Stamp(PieceKinds.IronCube, 0), "iron-1")] } };

        var found = IntentCheck.Check(stray).Single();

        await Assert.That(found.Rule).IsEqualTo(LayoutRules.IronInSpawn);
        await Assert.That(found.Severity).IsEqualTo(Severity.Complaint);
    }

    [Test]
    public async Task An_approach_wall_on_a_map_with_no_wool_is_complained_of()
    {
        var walled = Clean() with { Structures = new StructureIntent { Walls = [new WallStructure([[14, 20], [22, 20]], 17, Stamp(PieceKinds.Wall, 0), "wall-1")] } };

        await Assert.That(Rules(IntentCheck.Check(walled))).DoesNotContain(LayoutRules.WallWithoutWool);
        var found = IntentCheck.Check(walled with { Wools = [] }).Single(finding => finding.Rule == LayoutRules.WallWithoutWool);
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
            Protection = [new Rectangle(0, 20, 31, 40)],
            House = new RoomHouse { Wings = [.. red.House!.Wings, .. RoomHouse.Over(new Rectangle(12, 26, 23, 30)).Wings] },
        };

        var found = IntentCheck.Check(Clean() with { Spawns = [wide, Spawn(1, 76, 96)] });

        await Assert.That(Rules(found)).IsEquivalentTo(new[] { LayoutRules.BuildingFootprint, LayoutRules.RoomRegionSize });
    }
}
