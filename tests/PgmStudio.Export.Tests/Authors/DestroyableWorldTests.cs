using PgmStudio.Build.Recipes.Destroyables;
using PgmStudio.Build.Builder;
using System.Text.Json;
using PgmStudio.Build;
using PgmStudio.Export;
using PgmStudio.Geom;
using PgmStudio.Minecraft;
using PgmStudio.Pgm;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;

using PgmStudio.Tests;

namespace PgmStudio.Export.Tests;

using Dict = Dictionary<string, object?>;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Lay;
using PgmStudio.World;

/// <summary>
/// End-to-end DTM: a board stating a destroyable for each team, built to a world and a map.xml. The claim worth proving is OB8 —
/// that the region the XML emits actually contains the blocks the world stamped. PGM builds a destroyable's
/// goal from the blocks matching <c>materials</c> <i>inside</i> its region, and a region that misses them
/// yields a zero-health goal it accepts with nothing louder than a log warning. So the check here is the one
/// the export gate makes: at least one matching block inside the region.
/// </summary>
public sealed class DestroyableWorldTests
{
    // Two teams, each getting one destroyable on its own turned image of a generous island, which keeps the
    // structure clear of the terrain edge.
    private static readonly DestroyableIntent Marker = new() { Anchor = new Pt(15, 12, 0), Name = "Red Monument" };

    private static TestBoard Probe(DestroyableIntent red) =>
        new TestBoard(name: "DTM Probe").Land(5, -10, 25, 10, 12).Monument(red);

    private static (VoxelWorld World, Standing Standing) Build(DestroyableIntent red)
    {
        var built = Built(red);
        return (built.World, built.Standing);
    }

    private static BuiltWorld Built(DestroyableIntent red)
    {
        var board = Probe(red);
        return WorldBuilder.Build(board.Layout().ToJson(), board.Intent());
    }

    // ── the material a recipe is built of ──────────────────────────────────────────────
    [Test]
    public async Task A_cube_asking_for_obsidian_holds_none_and_is_refused()
    {
        var built = Built(Marker with { Recipe = "cube-3", Materials = "obsidian" });

        var refused = built.Declines.Where(f => f.Rule == ObjectiveRules.NothingToBreak).ToList();
        await Assert.That(refused).IsNotEmpty();
    }

    [Test]
    public async Task A_pillar_in_obsidian_draws_no_complaint()
    {
        // The default board: a pillar-3 in obsidian is exactly what obsidian is for, and half the corpus.
        var built = Built(Marker);
        await Assert.That(built.Declines.Any(f => f.Rule == ObjectiveRules.StyleMaterial)).IsFalse();
    }

    [Test]
    public async Task A_material_the_studio_cannot_build_is_corrected_rather_than_written_through()
    {
        var built = Built(Marker with { Materials = "diamond block" });

        var complaint = built.Declines.First(f => f.Rule == ObjectiveRules.StyleMaterial);
        await Assert.That(complaint.Message).Contains("diamond block");
        // A declared material matching nothing inside its own region is a goal at zero health (OB3).
        await Assert.That(built.Intent.Destroyables!.All(
            destroyable => built.Standing.MaterialOf(destroyable) == "obsidian")).IsTrue();
    }

    [Test]
    [Arguments(15, 1)]
    [Arguments(23, 0)]
    public async Task A_monument_anchored_in_a_spawn_room_is_refused_and_one_beside_the_room_is_not(int x, int refused)
    {
        var board = new TestBoard().Land(-30, -40, 30, -5, 12).Spawn(new Rectangle(10, -30, 20, -20), new Pt(15, 12, -25), 0, Side.South)
            .Monument(Marker with { Anchor = new Pt(x, 24, -25) });
        var built = WorldBuilder.Build(board.Layout().ToJson(), board.Intent());

        var findings = built.Ended?.Findings ?? [];

        await Assert.That(findings.Count(finding => finding is { Refuses: true, Rule: ObjectiveRules.GoalInARoom })).IsEqualTo(refused * 2);
        await Assert.That(findings.Count).IsEqualTo(refused * 2);
    }

    [Test]
    public async Task A_refusal_ends_the_build_at_the_close_of_its_stage_and_the_agent_is_told()
    {
        var board = new TestBoard().Land(-30, -40, 30, -5, 12).Spawn(new Rectangle(10, -30, 20, -20), new Pt(15, 12, -25), 0, Side.South)
            .Monument(Marker with { Anchor = new Pt(15, 24, -25) });
        var layout = board.Layout().ToJson();

        var ended = WorldBuilder.Build(layout, board.Intent());
        var whole = BuiltWorlds.Of(layout, board.Intent(), pastRefusals: true);

        await Assert.That(ended.Ended?.Stage).IsEqualTo(BuildStages.GamePieces);
        await Assert.That(ended.Provenance.Steps.Any(step => step.Stage is BuildStages.Paint or BuildStages.Populate)).IsFalse();
        await Assert.That(ended.Declines[0].Message).IsEqualTo(ended.Ended!.Findings[0].Message);
        await Assert.That(ended.Declines[0].Refuses).IsFalse();
        await Assert.That(ended.Ended.Findings[0].Message).Contains($"ended after {BuildStages.GamePieces}");
        await Assert.That(whole.Ended).IsNull();
        await Assert.That(whole.Provenance.Steps.Any(step => step.Stage == BuildStages.Paint)).IsTrue();

        var refused = MapExport.BuildAndWrite(new Dict(), layout, board.Intent());
        await Assert.That(refused.Refusal?.Findings.Select(finding => finding.Rule)).Contains(ObjectiveRules.GoalInARoom);
        var forced = MapExport.BuildAndWrite(new Dict(), layout, board.Intent(), overrideRefusals: true);
        await Assert.That(forced.World!.Provenance.Steps.Any(step => step.Stage == BuildStages.Paint)).IsTrue();
        await Assert.That(forced.Remarks!.Select(finding => finding.Rule)).Contains(ObjectiveRules.GoalInARoom);
    }

    [Test]
    public async Task Every_destroyables_region_contains_its_stamped_blocks()
    {
        var (world, standing) = Build(Marker);
        await Assert.That(standing.Intent.Destroyables!.Count).IsEqualTo(2);

        var doc = new Dict();
        IntentGenerator.Apply(doc, standing.Intent, standing);
        var regions = (Dict)doc["regions"]!;
        var emitted = (List<object?>)doc["destroyables"]!;
        await Assert.That(emitted.Count).IsEqualTo(2);

        foreach (var entry in emitted.Cast<Dict>())
        {
            var region = (Dict)regions[(string)entry["region"]!]!;
            var min = (Dict)region["min"]!;
            var max = (Dict)region["max"]!;

            // Walk the region exactly as PGM does — [min, max) on every axis — and count obsidian.
            var matching = 0;
            for (var x = (int)(double)min["x"]!; x < (int)(double)max["x"]!; x++)
            for (var y = (int)(double)min["y"]!; y < (int)(double)max["y"]!; y++)
            for (var z = (int)(double)min["z"]!; z < (int)(double)max["z"]!; z++)
                if (world.GetBlock(x, y, z).Id == Blocks.Obsidian) matching++;

            // The default pillar-3 is exactly 3 blocks, and all 3 must be inside — anything less means the
            // region and the stamp disagree, which is the silent failure OB8 exists to rule out.
            await Assert.That(matching).IsEqualTo(3);
        }
    }

    [Test]
    public async Task The_structure_floats_clear_of_the_terrain()
    {
        // The gap is the point: a destroyable sits above the surface so breaking it means committing to the
        // climb. If the box ever rested on the ground this would find the terrain block instead of air.
        var (world, standing) = Build(Marker);
        var box = standing.BoxOf(standing.Intent.Destroyables![0])!.Value;
        await Assert.That(world.GetBlock(box.MinX, box.MinY - 1, box.MinZ).Id).IsEqualTo(Blocks.Air);
        await Assert.That(world.GetBlock(box.MinX, box.MinY, box.MinZ).Id).IsEqualTo(Blocks.Obsidian);
        await Assert.That(box.Height).IsEqualTo(3);
    }

    [Test]
    public async Task The_material_the_author_named_is_the_block_that_lands()
    {
        var (world, standing) = Build(Marker with { Recipe = "cube-3", Materials = "ender stone" });
        var box = standing.BoxOf(standing.Intent.Destroyables![0])!.Value;
        await Assert.That(world.GetBlock(box.MinX, box.MinY, box.MinZ).Id).IsEqualTo(Blocks.EndStone);
        await Assert.That((box.Width, box.Height, box.Depth)).IsEqualTo((3, 3, 3));
    }

    [Test]
    public async Task Each_destroyable_stands_on_a_buried_5x5_bedrock_platform_with_a_chest_beside_it()
    {
        // MG23: a one-block-thick 5×5 plate, seated three courses beneath the ground under the goal, so
        // the goal cannot be undermined from below — and a defence chest standing on the ground over it.
        var (world, standing) = Build(Marker);
        await Assert.That(standing.Intent.Destroyables!.Count).IsEqualTo(2);

        foreach (var destroyable in standing.Intent.Destroyables!)
        {
            var anchorX = (int)Math.Round(destroyable.Anchor.X, MidpointRounding.AwayFromZero);
            var anchorZ = (int)Math.Round(destroyable.Anchor.Z, MidpointRounding.AwayFromZero);
            // The piece surfaces at y=12, so the ground's own top block is y=11 and the buried plate is y=8.
            var count = 0;
            for (var x = anchorX - 2; x <= anchorX + 2; x++)
            for (var z = anchorZ - 2; z <= anchorZ + 2; z++)
                if (world.GetBlock(x, 8, z).Id == Blocks.Bedrock) count++;
            await Assert.That(count).IsEqualTo(25);

            // The chest stands on the ground beside the monument, with the course over it carved so the lid
            // opens — walked up to rather than dug for. The space the plate's depth opened stays terrain.
            await Assert.That(world.GetBlock(anchorX, 12, anchorZ).Id).IsEqualTo(Blocks.Chest);
            await Assert.That(world.GetBlock(anchorX, 13, anchorZ).Id).IsEqualTo(Blocks.Air);
            await Assert.That(world.GetBlock(anchorX, 9, anchorZ).Id).IsNotEqualTo(Blocks.Chest);
            await Assert.That(world.GetBlock(anchorX, 11, anchorZ).Id).IsNotEqualTo(Blocks.Bedrock);
            await Assert.That(world.GetBlock(anchorX, 11, anchorZ).Id).IsNotEqualTo(Blocks.Air);
        }
    }

    [Test]
    public async Task Each_destroyable_carries_a_sky_marker_in_its_owning_teams_colour_above_the_build_cap()
    {
        // MG24: the marker floats clear of the build cap, out of build reach by construction. The cap is
        // the one the world build derived and wrote onto the intent, so this asserts the marker against what
        // the map actually declares rather than against a number restated here — the two agreeing is the
        // point. What the cap itself must be is asserted in BuildCeilingTests.
        var (world, standing) = Build(Marker);
        var floorY = standing.MaxHeight!.Value + BuildCeiling.MarkerOver;

        foreach (var destroyable in standing.Intent.Destroyables!)
        {
            var anchorX = (int)Math.Round(destroyable.Anchor.X, MidpointRounding.AwayFromZero);
            var anchorZ = (int)Math.Round(destroyable.Anchor.Z, MidpointRounding.AwayFromZero);
            var expectedDamage = destroyable.Owner == "red" ? 14 : 11;   // red / blue wool
            await Assert.That(world.GetBlock(anchorX, floorY + 1, anchorZ)).IsEqualTo((Blocks.Wool, expectedDamage));
        }
    }

    /// <summary>A floating goal is seated on the ground the world build solves under its column: the anchor
    /// states y 9, the mesa under it stands 30 high, and the default float of 4 puts the goal at 34.</summary>
    [Test]
    public async Task A_floating_goal_is_seated_on_the_ground_built_under_it_and_not_on_its_stated_height()
    {
        var intent = new TestBoard(name: "Mesa Probe").Monument(new DestroyableIntent { Anchor = new Pt(10, 9, 10) }).Intent();
        const string layoutJson = """
            {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
               {"id":"mesa","type":"rectangle","operation":"add",
                "min_x":-30,"min_z":-30,"max_x":30,"max_z":30,"height":30}
             ],"groups":[]} }]}
            """;

        var built = WorldBuilder.Build(layoutJson, intent);
        await Assert.That(built.Intent.Destroyables!.Count).IsEqualTo(2);
        foreach (var destroyable in built.Intent.Destroyables!)
            await Assert.That(built.Standing.BoxOf(destroyable)!.Value.MinY).IsEqualTo(34);
    }

    [Test]
    public async Task The_exported_xml_carries_the_destroyables_and_reads_back()
    {
        var (_, standing) = Build(Marker);
        var doc = new Dict();
        IntentGenerator.Apply(doc, standing.Intent, standing);

        var xml = XmlWriter.ToXml(Deserializer.FromDict(Serializer.ToDict(Deserializer.FromDict(doc))));
        await Assert.That(xml).Contains("<destroyables>");
        await Assert.That(xml).Contains("Red Monument");
        await Assert.That(xml).Contains("Blue Monument");

        // The round trip must survive a real parse, and the map must read as DTM off its modules alone —
        // nothing declares a <gamemode>.
        var reparsed = MapParser.ParseXmlString(xml);
        await Assert.That(reparsed.Destroyables.Count).IsEqualTo(2);
        await Assert.That(reparsed.Destroyables.All(d => d.IsObjective)).IsTrue();
        await Assert.That(reparsed.Gamemodes).Contains(Gamemodes.Dtm);
    }
    // ── the plate under a goal, and the ground it is measured from ─────────────────────────────────

    /// <summary>Two pieces eighteen courses apart, the goal standing on the low one two blocks from the seam,
    /// so its plate's fixed 5×5 reaches onto the high one. The plate is a square the goal did not choose, and
    /// a plate resolving its own depth over that square takes the tallest column in it — which on
    /// <c>opus5-tiefkreuz</c> put a 5×5 sheet of bedrock at y26 over a monument at y11 and left the monument
    /// with no plate at all.</summary>
    private static BuiltWorld Shelf()
    {
        var board = new TestBoard(name: "Shelf Probe").Land(10, -10, 35, 10, 12).Land(5, -10, 15, 10, 30)
            .Monument(new DestroyableIntent { Anchor = new Pt(16, 12, 5), Recipe = "pillar-3" });
        return WorldBuilder.Build(board.Layout().ToJson(), board.Intent());
    }

    [Test]
    public async Task The_plate_is_buried_under_the_ground_the_goal_stands_on_and_not_under_the_tallest_column_it_spans()
    {
        var built = Shelf();
        var world = built.World;
        var goals = built.Intent.Destroyables!;
        await Assert.That(goals.Count).IsEqualTo(2).Because("rot_180 gives the authored marker two images");
        var spanned = 0;

        foreach (var goal in goals)
        {
            var box = built.Standing.BoxOf(goal)!.Value;
            var groundTop = box.MinY - goal.Height.OverGround!.Value;                       // the surface the goal resolved on
            var plateY = groundTop - 1 - ObjectiveFootprint.PlateDepth;
            var (minX, minZ, maxX, maxZ) = ObjectiveFootprint.Centred(
                box.MinX, box.MinZ, ObjectiveFootprint.PlateSize, ObjectiveFootprint.PlateSize);
            (maxX, maxZ) = (maxX - 1, maxZ - 1);

            // The board this claim needs: the goal on the low shelf and the plate's own square reaching the
            // high one. Read over the whole column, because the shelf that lifted the plate stands well above
            // the goal — a read stopping at the goal's own floor is exactly the read that cannot see it.
            var tallest = groundTop;
            for (var x = minX; x <= maxX; x++)
            for (var z = minZ; z <= maxZ; z++)
                tallest = Math.Max(tallest, Top(world, x, z, VoxelWorld.MaxHeight - 1) + 1);
            if (tallest >= groundTop + 18) spanned++;

            for (var x = minX; x <= maxX; x++)
            for (var z = minZ; z <= maxZ; z++)
                await Assert.That(world.GetBlock(x, plateY, z).Id).IsEqualTo(Blocks.Bedrock)
                    .Because("the plate is one course, at the goal's own depth, over its whole square");

            await Assert.That(plateY).IsLessThan(box.MinY)
                .Because("a plate is buried under its goal, never over it");
            await Assert.That(world.GetBlock(box.MinX, tallest - 1 - ObjectiveFootprint.PlateDepth, box.MinZ).Id)
                .IsNotEqualTo(Blocks.Bedrock)
                .Because("the tallest column the square spans is not the ground this goal stands on");
        }

        await Assert.That(spanned).IsEqualTo(goals.Count)
            .Because("both images stand two blocks from the seam, which is what makes the two readings differ");
    }

    // ── an intent stated straight onto a flat board ──────────────────────────────────────────────
    private static string Flat(params (string Name, IEnumerable<int[]> Blocks)[] recipes) =>
        System.Text.Json.JsonSerializer.Serialize(new
        {
            layers = new[]
            {
                new
                {
                    id = "ground", base_y = 0,
                    layout = new
                    {
                        shapes = new[] { new { id = "a", type = "rectangle", operation = "add", min_x = -40, min_z = -40, max_x = 40, max_z = 40, height = 8 } },
                        groups = Array.Empty<object>(),
                    },
                },
            },
            dressing = new
            {
                recipes = recipes.ToDictionary(held => held.Name, held => new { kind = "blocks", parts = new[] { new { name = "body", blocks = held.Blocks.ToArray() } } }),
            },
        });

    private static readonly string FlatLayout = Flat(("seal", Solid(10, 11, 6)));

    // A solid box of end stone about its column, leaning one block toward +x and +z where a side is even.
    private static IEnumerable<int[]> Solid(int width, int height, int depth) =>
        ColumnRect.FromSize(0, 0, 1, 1).Middle(width, depth).Box(0, height - 1).Blocks()
            .Select(at => new[] { at.X, at.Y, at.Z, Blocks.EndStone, 0 });

    private static MapIntent OnFlat(params DestroyableIntent[] destroyables) => new()
    {
        Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
        Spawns = [new SpawnIntent { Team = "red", X = -20, Z = 0, Height = new Height.Absolute(9) }, new SpawnIntent { Team = "blue", X = 20, Z = 0, Height = new Height.Absolute(9), Turn = 180 }],
        Destroyables = [.. destroyables],
    };

    [Test]
    public async Task The_build_leaves_a_goal_as_its_author_stated_it()
    {
        var stated = new DestroyableIntent
        {
            Id = "red-gate", Owner = "red", Name = "Red Gate", Recipe = "pillar-2", Materials = "obsidian",
            Seal = true, Repairable = true, StampsOff = [StampSwitches.Marker], Stamp = new PieceId("destroyable", "red-gate", 0),
            Anchor = new Pt(0, 9, 0),
        };
        var built = WorldBuilder.Build(FlatLayout, OnFlat(stated));

        await Assert.That(built.Intent.Destroyables!.Single() with { Shape = null }).IsEqualTo(stated);
        await Assert.That(built.Standing.BoxOf(stated)).IsNotNull();
    }

    // ── a block of a stated size, grounded ─────────────────────────────────────────────────────────
    // An end-stone seal 10 by 11 by 6 whose floor is y 5, three courses under the flat board's surface: the box
    // runs x -4..5 (the even width leans one block toward +x), y 5..15 and z -2..3.
    private static readonly BlockCuboid SealBox = BlockCuboid.FromLast(-4, 5, -2, 5, 15, 3);

    private static DestroyableIntent GroundedSeal() => new()
    {
        Id = "red-seal", Owner = "red", Name = "Red Seal", Recipe = "seal", Materials = "end stone",
        Seal = true, Height = new Height.Absolute(5), Anchor = new Pt(0, 5, 0),
        Stamp = new PieceId("destroyable", "red-seal", 0),
    };

    [Test]
    public async Task A_grounded_seal_block_is_its_stated_box_of_its_material_over_the_ground_and_its_region()
    {
        var built = WorldBuilder.Build(FlatLayout, OnFlat(GroundedSeal()));

        var goal = built.Intent.Destroyables!.Single();
        await Assert.That(built.Standing.BoxOf(goal)).IsEqualTo(SealBox);
        await Assert.That(built.Standing.MaterialOf(goal)).IsEqualTo("end stone");
        var laid = 0;
        for (var x = SealBox.MinX - 1; x <= SealBox.MaxX; x++)
        for (var y = SealBox.MinY; y < SealBox.MaxY; y++)
        for (var z = SealBox.MinZ - 1; z <= SealBox.MaxZ; z++)
            if (built.World.GetBlock(x, y, z).Id == Blocks.EndStone) laid++;
        await Assert.That(laid).IsEqualTo(10 * 11 * 6);

        var doc = new Dict();
        IntentGenerator.Apply(doc, built.Intent, built.Standing);
        var entry = ((List<object?>)doc["destroyables"]!).Cast<Dict>().Single();
        var region = (Dict)((Dict)doc["regions"]!)[(string)entry["region"]!]!;
        var min = (Dict)region["min"]!;
        var max = (Dict)region["max"]!;
        await Assert.That(new[] { (double)min["x"]!, (double)min["y"]!, (double)min["z"]! }).IsEquivalentTo(new[] { -4.0, 5.0, -2.0 });
        await Assert.That(new[] { (double)max["x"]!, (double)max["y"]!, (double)max["z"]! }).IsEquivalentTo(new[] { 6.0, 16.0, 4.0 });
    }

    /// <summary>A recipe that is no box stands as stated, its copy the exact mirror image of it, and map.xml names a
    /// region holding every block of it.</summary>
    [Test]
    public async Task A_monument_that_is_no_box_stands_block_for_block_and_its_copy_is_its_image()
    {
        var blocks = new[] { (0, 0, 0), (1, 0, 0), (0, 1, 1), (-2, 2, 0) };
        var layout = Flat(("odd", blocks.Select(at => new[] { at.Item1, at.Item2, at.Item3, Blocks.EndStone, 0 })));
        var red = new DestroyableIntent
        {
            Id = "red", Owner = "red", Name = "Red", Recipe = "odd", Materials = "end stone", Seal = true,
            Height = new Height.Absolute(12), Anchor = new Pt(10, 12, 5), Stamp = new PieceId("destroyable", "odd", 0),
        };
        var intent = OnFlat(red) with { Symmetry = new Fold(FoldMode.MirrorX) };
        var built = WorldBuilder.Build(layout, intent.Played());

        var fold = built.Intent.Symmetry!;
        foreach (var goal in built.Intent.Destroyables!)
        {
            var origin = ObjectiveFootprint.AnchorCell(goal.Anchor);
            var turn = fold.ImageTurn(goal.Stamp.Image);
            foreach (var (x, y, z) in blocks)
            {
                var (dx, dz) = turn.Direction(x, z);
                await Assert.That(built.World.GetBlock(origin.X + dx, 12 + y, origin.Z + dz).Id).IsEqualTo(Blocks.EndStone);
            }
            await Assert.That(built.Standing.BoxOf(goal)!.Value.Size.Volume).IsGreaterThan(blocks.Length);
        }
        await Assert.That(built.Intent.Destroyables!.Count).IsEqualTo(2);
    }

    [Test]
    public async Task A_grounded_monument_is_asked_no_float_and_no_plate()
    {
        var built = WorldBuilder.Build(FlatLayout, OnFlat(GroundedSeal(),
            new DestroyableIntent
            {
                Id = "blue-pillar", Owner = "blue", Name = "Blue Pillar", Recipe = "pillar-1", Height = new Height.Absolute(8),
                Anchor = new Pt(20, 8, 20), Stamp = new PieceId("destroyable", "blue-pillar", 0),
            }));

        var findings = MapCriteria.OfGoals(built).Concat(MapCriteria.Failing(MapWalk.Built(built, null))).ToList();
        await Assert.That(findings.Any(finding => finding.Rule is ObjectiveRules.FloatShort
                                                    or LayoutRules.MonumentPlatform)).IsFalse();
        await Assert.That(built.Standing.BoxOf(built.Intent.Destroyables!.Single(goal => goal.Owner == "blue")))
            .IsEqualTo(BlockCuboid.FromLast(20, 8, 20, 20, 8, 20));
    }

    private static int Top(VoxelWorld world, int x, int z, int ymax)
    {
        for (var y = ymax; y >= 0; y--)
            if (world.GetBlock(x, y, z).Id != Blocks.Air) return y;
        return -1;
    }
}
