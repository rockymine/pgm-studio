using PgmStudio.World;
using PgmStudio.Build.Builder;
using System.Text.Json;
using PgmStudio.Build;
using PgmStudio.Vocabulary;
using PgmStudio.Geom;
using PgmStudio.Export;
using PgmStudio.Minecraft;
using PgmStudio.Pgm;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;

using PgmStudio.Tests;

namespace PgmStudio.Export.Tests;

using Dict = Dictionary<string, object?>;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

/// <summary>
/// End-to-end DTC: a board stating a core for each team, built to a world and a map.xml. The claims worth proving are that the
/// casing actually encloses lava (a core that leaks on its own, or never leaks, is not a goal) and that the
/// emitted region contains both — the same OB8 check the destroyable path makes.
/// </summary>
public sealed class CoreWorldTests
{
    private static readonly CoreIntent Marker = new() { Anchor = new Pt(15, 12, 0) };

    private static (VoxelWorld World, Standing Standing) Build(CoreIntent red)
    {
        var board = new TestBoard(name: "DTC Probe").Land(5, -10, 25, 10, 12).Core(red);
        var built = WorldBuilder.Build(board.Layout().ToJson(), board.Intent());
        return (built.World, built.Standing);
    }

    [Test]
    public async Task The_default_casing_is_a_5x5x5_obsidian_shell_around_3x3x3_lava()
    {
        var (world, standing) = Build(Marker);
        await Assert.That(standing.Intent.Cores!.Count).IsEqualTo(2);
        var box = standing.BoxOf(standing.Intent.Cores![0])!.Value;
        await Assert.That((box.Width, box.Height, box.Depth)).IsEqualTo((5, 5, 5));

        int obsidian = 0, lava = 0;
        for (var x = box.MinX; x < box.MaxX; x++)
        for (var y = box.MinY; y < box.MaxY; y++)
        for (var z = box.MinZ; z < box.MaxZ; z++)
        {
            var id = world.GetBlock(x, y, z).Id;
            if (id == Blocks.Obsidian) obsidian++;
            else if (id is Blocks.Lava or Blocks.StationaryLava) lava++;
        }
        // 125 cells: a 3×3×3 lava interior fully wrapped by 98 obsidian — DC1's modal core.
        await Assert.That(lava).IsEqualTo(27);
        await Assert.That(obsidian).IsEqualTo(125 - 27);
    }

    [Test]
    public async Task A_resolved_core_names_the_stamp_that_owns_its_blocks()
    {
        var board = new TestBoard(name: "DTC Probe").Land(5, -10, 25, 10, 12).Core(Marker);
        var built = WorldBuilder.Build(board.Layout().ToJson(), board.Intent());

        foreach (var core in built.Intent.Cores!)
            await Assert.That(built.Provenance.BlocksOf(core.Stamp).Count).IsGreaterThan(0);
    }

    [Test]
    public async Task The_lava_is_fully_enclosed_and_the_cap_is_on_by_default()
    {
        // 65% of corpus cores cap the lava; open-top is a real but minority style, hence a flag.
        var (world, standing) = Build(Marker);
        var box = standing.BoxOf(standing.Intent.Cores![0])!.Value;
        var midX = (box.MinX + box.LastX) / 2;
        var midZ = (box.MinZ + box.LastZ) / 2;
        await Assert.That(world.GetBlock(midX, box.LastY, midZ).Id).IsEqualTo(Blocks.Obsidian);
        await Assert.That(world.GetBlock(midX, box.LastY - 1, midZ).Id).IsEqualTo(Blocks.StationaryLava);
        // and the floor, or the lava would drain the moment the map loaded
        await Assert.That(world.GetBlock(midX, box.MinY, midZ).Id).IsEqualTo(Blocks.Obsidian);
    }

    [Test]
    public async Task Open_top_lifts_the_lava_to_the_rim()
    {
        var (world, standing) = Build(Marker with { Recipe = "core-5-open" });
        var box = standing.BoxOf(standing.Intent.Cores![0])!.Value;
        var midX = (box.MinX + box.LastX) / 2;
        var midZ = (box.MinZ + box.LastZ) / 2;
        await Assert.That(world.GetBlock(midX, box.LastY, midZ).Id).IsEqualTo(Blocks.StationaryLava);
    }

    [Test]
    public async Task The_casing_floats_clear_of_the_terrain_so_leaked_lava_can_fall()
    {
        var (world, standing) = Build(Marker);
        var box = standing.BoxOf(standing.Intent.Cores![0])!.Value;
        await Assert.That(world.GetBlock(box.MinX, box.MinY - 1, box.MinZ).Id).IsEqualTo(Blocks.Air);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task A_goal_with_its_loot_switched_off_has_no_chest_under_it(bool off)
    {
        string[]? switched = off ? [StampSwitches.Loot] : null;
        var board = new TestBoard(name: "Chest Probe").Land(5, -20, 45, 20, 12).Core(Marker with { StampsOff = switched })
            .Monument(new DestroyableIntent { Name = "Monument", Anchor = new Pt(35, 12, 0), StampsOff = switched });
        var built = WorldBuilder.Build(board.Layout().ToJson(), board.Intent());

        await Assert.That(built.Provenance.Pieces.Count(piece => piece.Id.Kind == PieceKinds.Chest)).IsEqualTo(off ? 0 : 4);
        await Assert.That(built.World.GetBlock(15, 12, 0).Id).IsEqualTo(off ? Blocks.Air : Blocks.Chest);
    }

    [Test]
    public async Task A_core_at_a_course_has_no_chest_under_it()
    {
        var (world, _) = Build(Marker with { Height = new Height.Absolute(13) });

        await Assert.That(world.GetBlock(15, 12, 0).Id).IsNotEqualTo(Blocks.Chest);
        await Assert.That(world.GetBlock(15, 13, 0).Id).IsEqualTo(Blocks.Obsidian);
    }

    [Test]
    public async Task Every_cores_region_contains_its_casing_and_its_lava()
    {
        var (world, standing) = Build(Marker);
        var doc = new Dict();
        IntentGenerator.Apply(doc, standing.Intent, standing);
        var regions = (Dict)doc["regions"]!;
        var emitted = (List<object?>)doc["cores"]!;
        await Assert.That(emitted.Count).IsEqualTo(2);

        foreach (var entry in emitted.Cast<Dict>())
        {
            var region = (Dict)regions[(string)entry["region"]!]!;
            var min = (Dict)region["min"]!;
            var max = (Dict)region["max"]!;

            int obsidian = 0, lava = 0;
            for (var x = (int)(double)min["x"]!; x < (int)(double)max["x"]!; x++)
            for (var y = (int)(double)min["y"]!; y < (int)(double)max["y"]!; y++)
            for (var z = (int)(double)min["z"]!; z < (int)(double)max["z"]!; z++)
            {
                var id = world.GetBlock(x, y, z).Id;
                if (id == Blocks.Obsidian) obsidian++;
                else if (id is Blocks.Lava or Blocks.StationaryLava) lava++;
            }
            // Walked with PGM's own [min, max) semantics: the whole core, nothing clipped.
            await Assert.That(obsidian).IsEqualTo(98);
            await Assert.That(lava).IsEqualTo(27);
        }
    }

    [Test]
    public async Task Each_core_carries_a_sky_marker_in_its_owning_teams_colour_above_the_build_cap()
    {
        // MG24: the marker floats clear of BuildIntent.MaxHeight (globals surface 9 + headroom 11 = 20
        // here) — above build height, so it cannot be reached or griefed.
        var (world, standing) = Build(Marker);
        var floorY = standing.MaxHeight!.Value + BuildCeiling.MarkerOver;

        foreach (var core in standing.Intent.Cores!)
        {
            var anchorX = (int)Math.Round(core.Anchor.X, MidpointRounding.AwayFromZero);
            var anchorZ = (int)Math.Round(core.Anchor.Z, MidpointRounding.AwayFromZero);
            var expectedDamage = core.Owner == "red" ? 14 : 11;   // red / blue wool
            await Assert.That(world.GetBlock(anchorX, floorY + 1, anchorZ)).IsEqualTo((Blocks.Wool, expectedDamage));
        }
    }

    [Test]
    public async Task The_exported_xml_carries_the_cores_and_reads_back_as_DTC()
    {
        var (_, standing) = Build(Marker);
        var doc = new Dict();
        IntentGenerator.Apply(doc, standing.Intent, standing);

        var xml = XmlWriter.ToXml(Deserializer.FromDict(Serializer.ToDict(Deserializer.FromDict(doc))));
        await Assert.That(xml).Contains("<cores>");

        var reparsed = MapParser.ParseXmlString(xml);
        await Assert.That(reparsed.Cores.Count).IsEqualTo(2);
        await Assert.That(reparsed.Cores.Select(c => c.Owner)).IsEquivalentTo(new[] { "red-team", "blue-team" });
        // Nothing declares a <gamemode>; the map reads as DTC off its modules alone.
        await Assert.That(reparsed.Gamemodes).IsEquivalentTo(new[] { Gamemodes.Dtc });
    }
    /// <summary>A core stating only its owner and anchor casts the default casing: a caller that omits a key
    /// gets the modal core rather than a casing of no size: a <c>&lt;core&gt;</c>
    /// over a region holding nothing is a goal at zero health, and the export answers 200 for it.</summary>
    [Test]
    public async Task A_core_built_by_hand_floats_and_leaks_by_the_defaults()
    {
        var core = new CoreIntent { Owner = "red-team", Anchor = new Pt(0, 12, 0) };

        await Assert.That(core.Height.OverGround).IsEqualTo(ObjectiveDefaults.CoreOver);
        await Assert.That(core.Leak).IsEqualTo(ObjectiveDefaults.CoreLeak);
    }

    /// <summary>The same for a hand-built destroyable: a material it counts, and the air under it that keeps it off
    /// the ground, where a float of zero puts the goal on the terrain and covering it is trivial.</summary>
    [Test]
    public async Task A_destroyable_built_by_hand_carries_a_material_and_its_float()
    {
        var destroyable = new DestroyableIntent { Owner = "red-team", Anchor = new Pt(0, 12, 0) };

        await Assert.That(destroyable.Counted).IsEqualTo(ObjectiveDefaults.Materials);
        await Assert.That(destroyable.Height.OverGround).IsEqualTo(ObjectiveDefaults.DestroyableOver);
    }

    // ── a recipe of any shape ──────────────────────────────────────────────────────

    // A 4x4x4 casing round 2x2x2 of lava, without its eight corner blocks.
    private static readonly (int X, int Y, int Z, int Id)[] Rounded =
    [
        .. from x in Enumerable.Range(-1, 4) from y in Enumerable.Range(0, 4) from z in Enumerable.Range(-1, 4)
           where !(x is -1 or 2 && y is 0 or 3 && z is -1 or 2)
           select (x, y, z, x is 0 or 1 && y is 1 or 2 && z is 0 or 1 ? Blocks.StationaryLava : Blocks.Obsidian),
    ];

    private static BuiltWorld Cored(params (int X, int Y, int Z, int Id)[] blocks)
    {
        var layout = DestroyableWorldTests.Flat(("own", blocks.Select(block => new[] { block.X, block.Y, block.Z, block.Id, 0 })));
        var red = new CoreIntent
        {
            Id = "red", Owner = "red", Recipe = "own", Height = new Height.Absolute(14), Anchor = new Pt(10, 14, 5),
            Stamp = new PieceId("core", "own", 0),
        };
        var intent = DestroyableWorldTests.OnFlat() with { Cores = [red], Symmetry = new Fold(FoldMode.MirrorX) };
        return WorldBuilder.Build(layout, intent.Played());
    }

    [Test]
    public async Task A_core_without_its_corners_stands_block_for_block_and_so_does_its_copy()
    {
        var built = Cored(Rounded);

        await Assert.That(built.Declines.Where(f => f.Refuses)).IsEmpty();
        var fold = built.Intent.Symmetry!;
        foreach (var goal in built.Intent.Cores!)
        {
            var origin = ObjectiveFootprint.AnchorCell(goal.Anchor);
            var turn = fold.ImageTurn(goal.Stamp.Image);
            foreach (var (x, y, z, id) in Rounded)
            {
                var (dx, dz) = turn.Direction(x, z);
                await Assert.That(built.World.GetBlock(origin.X + dx, 14 + y, origin.Z + dz).Id).IsEqualTo(id);
            }
            var (ox, oz) = turn.Direction(-1, -1);
            await Assert.That(built.World.GetBlock(origin.X + ox, 14, origin.Z + oz).Id).IsEqualTo(Blocks.Air);
            await Assert.That(built.Standing.BoxOf(goal)!.Value.Size).IsEqualTo(new BlockSize(4, 4, 4));
        }
        await Assert.That(built.Intent.Cores!.Count).IsEqualTo(2);
    }

    [Test]
    public async Task A_core_with_lava_open_on_top_stands()
    {
        var built = Cored([.. Rounded.Where(block => !(block.Y == 3 && block.X is 0 or 1 && block.Z is 0 or 1))]);

        await Assert.That(built.Declines.Where(f => f.Refuses)).IsEmpty();
    }

    [Test]
    public async Task A_core_with_lava_open_to_a_side_is_refused()
    {
        var built = Cored([.. Rounded.Where(block => (block.X, block.Y, block.Z) != (-1, 1, 0))]);

        await Assert.That(built.Declines.Any(f => f.Rule == ObjectiveRules.CoreLavaOpen)).IsTrue();
    }

    [Test]
    public async Task A_core_without_lava_is_refused()
    {
        var built = Cored([(0, 0, 0, Blocks.Obsidian)]);

        await Assert.That(built.Declines.Any(f => f.Rule == ObjectiveRules.CoreWithoutLava)).IsTrue();
    }

    [Test]
    public async Task A_core_without_obsidian_is_refused()
    {
        var built = Cored([.. Rounded.Select(block => block.Id == Blocks.Obsidian ? (block.X, block.Y, block.Z, Blocks.Bedrock) : block)]);

        await Assert.That(built.Declines.Any(f => f.Rule == ObjectiveRules.CoreWithoutObsidian)).IsTrue();
    }
}
