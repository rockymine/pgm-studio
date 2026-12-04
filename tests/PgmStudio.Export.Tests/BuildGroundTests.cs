using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Dressing;
using PgmStudio.Minecraft.Painting;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Pgm.Sketch;
using PgmStudio.Pgm.Stepwise;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Tests;

/// <summary>The ground a stepwise process made, as the build stands on it: its blocks as handed over, its runs
/// on the layers a placement names, and one history entry per ground step.</summary>
public sealed class BuildGroundTests
{
    [Test]
    public async Task The_last_ground_step_is_laid_with_every_block_kept()
    {
        var ground = BuildGround.OfSteps(StepwiseFixture.Boxed());
        var world = ground.Terrain.World;

        await Assert.That(world.GetBlock(8, 0, 8).Id).IsEqualTo(36);
        await Assert.That(world.GetBlock(0, 15, 0).Id).IsEqualTo(Blocks.Bedrock);
        await Assert.That(world.GetBlock(4, 10, 0).Id).IsEqualTo(Blocks.Bedrock);
        await Assert.That(world.GetBlock(0, 5, 0).Id).IsEqualTo(Blocks.Air);
        await Assert.That(ground.MadeLayers.Count).IsEqualTo(0);
    }

    [Test]
    public async Task A_run_under_the_surface_is_on_the_space_it_floors_or_counted_down()
    {
        var named = BuildGround.OfSteps(StepwiseFixture.Boxed(), [StepwiseFixture.Hall]);
        var counted = BuildGround.OfSteps(StepwiseFixture.Boxed());

        await Assert.That(named.Columns.Where(run => run.Cell == (0, 0)).Select(run => (run.YFloor, run.YTop, run.Layer)).ToList())
            .IsEquivalentTo(new[] { (15, 17, SketchLayer.GroundId), (0, 5, "hall") });
        await Assert.That(counted.Columns.Single(run => run.Cell == (0, 0) && run.YTop == 5).Layer).IsEqualTo("under 1");
        await Assert.That(named.Terrain.SurfaceFor("hall")[(0, 0)]).IsEqualTo(5);
        await Assert.That(named.Terrain.Ground[(0, 0)]).IsEqualTo(17);
        await Assert.That(named.Terrain.Ground[(10, 10)]).IsEqualTo(5);
    }

    [Test]
    public async Task A_ground_run_in_the_studio_is_fanned_over_the_whole_board_one_history_entry_a_step()
    {
        var board = new StepwiseBoard("two roads", "rot_180", 0, 0, new BlockRect(-20, 0, 20, 30), 0, 32,
        [
            new Place("main", "the road", PlaceShapes.Line, [[-0.5, -0.5, 10], [6, 8, 10], [4, 15, 11], [-5, 21, 12]], Kind: PlaceKinds.Road),
            new Place("branch", "to the camp", PlaceShapes.Line, [[-2, 18, 12], [-9, 20, 12], [-15, 24, 13]], Kind: PlaceKinds.Road),
        ]);
        var road = new RoadParameters(Width: 3);
        var steps = StepwiseGround.Run(board,
            [Floor.Rectangle(4), Road.Lay("main", road), Road.Lay("branch", road with { Leaves = "main" })]);

        var ground = BuildGround.OfSteps(steps);

        await Assert.That(ground.History!.Select(entry => entry.Stage).ToList())
            .IsEquivalentTo(new[] { "floor", "road main", "road branch" });
        await Assert.That(ground.Terrain.Ground.Count).IsEqualTo(40 * 60);
        var unpaired = ground.Terrain.Ground.Count(cell => ground.Terrain.Ground[(-1 - cell.Key.X, -1 - cell.Key.Z)] != cell.Value);
        await Assert.That(unpaired).IsEqualTo(0);
        await Assert.That(ground.Terrain.Ground.Values.Max()).IsGreaterThan(4);
        await Assert.That(steps.Record!.Entry("road branch")!.Read).IsEquivalentTo(new[] { "branch", "main" });
    }

    [Test]
    public async Task The_history_holds_each_ground_step_with_the_courses_it_changed()
    {
        var history = BuildGround.OfSteps(StepwiseFixture.Boxed()).History!;

        await Assert.That(history.Select(entry => entry.Stage).ToList()).IsEquivalentTo(new[] { "1 the plate", "3 the box" });
        await Assert.That(history[0].Courses[(10, 10)]).IsEqualTo((0, 4));
        await Assert.That(history[1].Courses[(0, 0)]).IsEqualTo((15, 16));
        await Assert.That(history[1].Courses[(8, 8)]).IsEqualTo((0, 0));
        await Assert.That(history[1].Courses.ContainsKey((10, 10))).IsFalse();
    }

    [Test]
    public async Task A_wool_room_stood_in_the_space_floors_on_it_and_leaves_its_roof_closed()
    {
        var intent = new MapIntent
        {
            Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
            Wools = [new WoolIntent
            {
                Owner = "blue", Color = "blue", Spawn = new Pt(0.5, 5, 0.5), Layer = "hall",
                Protection = [new Rect(-3, -3, 4, 4)], Doors = [StatedDoor.Centred(RoomEdge.PosX)],
            }],
        };

        var built = WorldBuilder.BuildOn(BuildGround.OfSteps(StepwiseFixture.Boxed(), [StepwiseFixture.Hall]), intent, Options());

        await Assert.That(built.ResolvedIntent.Wools![0].Spawn.Y).IsEqualTo(4);
        for (var x = -4; x <= 4; x++)
            for (var z = -4; z <= 4; z++)
                await Assert.That(built.World.GetBlock(x, 15, z).Id).IsEqualTo(Blocks.Bedrock);
    }

    internal static BuildOptions Options() => new(
        RoomStyleScope.StylesOf((SketchLayout?)null), DressingSymmetry.None,
        (_, _, _) => new CellPaint(TerrainTheme.Default), [], [], [], null, null);
}
