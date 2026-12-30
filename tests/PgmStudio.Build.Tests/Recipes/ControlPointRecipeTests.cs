using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.ControlPoints;
using PgmStudio.Vocabulary;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Lay;
using PgmStudio.Geom;
using PgmStudio.World;
using PgmStudio.Tests;

namespace PgmStudio.Build.Tests;

/// <summary>
/// The CP/KotH pad. The invariant every case here turns on is that a hill is <b>ground</b>: a destroyable
/// and a core float, and a pad that did would be a hill nobody could stand on — so the pad replaces the top
/// course of the terrain and the capture volume is the air over it.
/// </summary>
public sealed class ControlPointRecipeTests
{
    // surfaceTop is the topmost AIR cell, so solid ground ends one block below it.
    private static Dictionary<Column, int> FlatSurface(int y = 64)
    {
        var top = new Dictionary<Column, int>();
        for (var x = -16; x <= 16; x++)
        for (var z = -16; z <= 16; z++)
            top[(x, z)] = y;
        return top;
    }

    private static readonly PieceId Point = new(PieceKinds.ControlPoint, "hill", 0);

    // A pad laid at the origin with its skirt, the world, and its pad and capture boxes read from the record.
    private static (VoxelWorld World, BlockCuboid Pad, BlockCuboid Capture) Laid(
        Dictionary<Column, int> surface, int size, bool round = false, VoxelWorld? world = null)
    {
        world ??= new VoxelWorld();
        var record = new WorldProvenance().Grounded(surface);
        var point = new ControlPointSettings(size, round ? ControlPointShapes.Disc : ControlPointShapes.Square);
        var placement = new Placement(new Frame((0, 0)), new Height.Area(-1));
        var level = Placer.FloorOf(record, ControlPointRecipe.Build(point), placement)(default);
        Placer.Place(world, record, ControlPointRecipe.Build(point with
        {
            Falls = [.. ControlPointRecipe.Build(point).Footprint.Select(cell => new ColumnCourse(cell, level - surface[cell]))],
        }), placement, Point);
        var pad = record.LaidBox(Point, StampParts.Pad)!.Value;
        return (world, pad, ObjectiveFootprint.Capture(pad));
    }

    // ── the pad is the ground, not a thing standing on it ───────────────────────────
    [Test]
    public async Task The_pad_replaces_the_top_course_of_the_terrain()
    {
        var (_, pad, _) = Laid(FlatSurface(64), 7);
        // Ground ends at 63; the pad is that course, not the air at 64.
        await Assert.That(pad.MinY).IsEqualTo(63);
        await Assert.That(pad.Height).IsEqualTo(1);
    }

    [Test]
    [Arguments(3)]
    [Arguments(5)]
    [Arguments(7)]
    [Arguments(11)]
    public async Task The_pad_is_square_and_the_size_it_was_asked_for(int size)
    {
        var (_, pad, _) = Laid(FlatSurface(), size);
        await Assert.That(pad.Width).IsEqualTo(size);
        await Assert.That(pad.Depth).IsEqualTo(size);
    }

    // A disc is centred on its pad's middle, so the pie PGM sweeps about the middle of the colour-affected blocks
    // sweeps about the disc's: every side is laid as far out as its opposite, and the corners stay ground.
    [Test]
    [Arguments(7)]
    [Arguments(9)]
    [Arguments(11)]
    [Arguments(15)]
    public async Task A_disc_pad_is_round_about_its_middle_and_leaves_the_corners(int size)
    {
        var middle = size / 2.0;
        var cells = ControlPointRecipe.Build(new ControlPointSettings(size, ControlPointShapes.Disc)).Footprint.ToHashSet();
        var corner = ObjectiveFootprint.Centred(0, 0, size, size);
        var round = from x in Enumerable.Range(0, size) from z in Enumerable.Range(0, size)
                    where Math.Pow(x + 0.5 - middle, 2) + Math.Pow(z + 0.5 - middle, 2) <= middle * middle
                    select new Column(corner.MinX + x, corner.MinZ + z);
        await Assert.That(cells.SetEquals(round)).IsTrue();
    }

    // The whole point of the volume: a player standing on the pad occupies the block above it, so a capture
    // region that does not reach there is a hill nobody can take.
    [Test]
    public async Task The_capture_volume_holds_the_block_a_standing_player_occupies()
    {
        var (_, pad, capture) = Laid(FlatSurface(64), 7);

        await Assert.That(capture.MinY).IsEqualTo(pad.MinY);
        await Assert.That(capture.LastY).IsGreaterThanOrEqualTo(pad.MinY + 1);
        await Assert.That(capture.Height).IsEqualTo(ObjectiveDefaults.ControlPointCaptureHeight);
    }

    [Test]
    public async Task The_capture_volume_covers_exactly_the_pads_footprint()
    {
        var (_, pad, capture) = Laid(FlatSurface(), 9);
        await Assert.That(capture.MinX).IsEqualTo(pad.MinX);
        await Assert.That(capture.LastX).IsEqualTo(pad.LastX);
        await Assert.That(capture.MinZ).IsEqualTo(pad.MinZ);
        await Assert.That(capture.LastZ).IsEqualTo(pad.LastZ);
    }

    // ── what it lays ────────────────────────────────────────────────────────────────
    [Test]
    public async Task Every_block_of_the_pad_is_laid_in_a_colour_affected_material()
    {
        var (world, pad, _) = Laid(FlatSurface(64), 7);

        for (var x = pad.MinX; x < pad.MaxX; x++)
        for (var z = pad.MinZ; z < pad.MaxZ; z++)
        {
            await Assert.That(world.GetBlock(x, pad.MinY, z).Id).IsEqualTo(Blocks.StainedClay);
            await Assert.That(world.GetBlock(x, pad.MinY, z).Data).IsEqualTo(0);   // white = the neutral PGM restores
        }
    }

    // ── uneven ground ───────────────────────────────────────────────────────────────
    // A pad that followed a slope would draw its progress pie across several courses, so it is laid level —
    // at the highest ground it spans, which is also what keeps it from being buried.
    [Test]
    public async Task The_pad_is_level_at_the_highest_ground_it_spans()
    {
        var surface = FlatSurface(64);
        foreach (var z in new[] { -1, 0, 1 }) surface[(2, z)] = 68;   // a lip under one side

        var (_, pad, _) = Laid(surface, 7);
        await Assert.That(pad.MinY).IsEqualTo(67);
    }

    [Test]
    public async Task Where_the_ground_falls_away_the_pad_skirts_down_to_meet_it()
    {
        var surface = FlatSurface(64);
        foreach (var z in new[] { -1, 0, 1 }) surface[(2, z)] = 68;

        var (world, pad, _) = Laid(surface, 7);

        // The low columns are filled from the pad course down to their own ground: no air under the pad.
        for (var y = pad.MinY; y > 63; y--)
            await Assert.That(world.GetBlock(0, y, 0).Id).IsEqualTo(Blocks.StainedClay);
        // And the ground the column already had is left where it was.
        await Assert.That(world.GetBlock(0, 63, 0).Id).IsNotEqualTo(Blocks.StainedClay);
    }

    // A pad over a drop must not build a tower down to the void.
    [Test]
    public async Task The_skirt_stops_after_a_bounded_fall()
    {
        var surface = FlatSurface(64);
        surface[(0, 0)] = 4;   // a column that falls away to nothing

        var (world, pad, _) = Laid(surface, 7);

        await Assert.That(world.GetBlock(0, pad.MinY - ControlPointRecipe.MaxSkirt, 0).Id).IsEqualTo(Blocks.StainedClay);
        await Assert.That(world.GetBlock(0, pad.MinY - ControlPointRecipe.MaxSkirt - 1, 0).Id).IsEqualTo(Blocks.Air);
    }

    // ── the volume is cleared ───────────────────────────────────────────────────────
    [Test]
    public async Task Laying_the_pad_leaves_it_and_empties_the_air_over_it()
    {
        var world = new VoxelWorld();
        for (var y = 64; y < 64 + ObjectiveDefaults.ControlPointCaptureHeight; y++) world.SetBlock(0, y, 0, Blocks.Stone);
        var (_, pad, capture) = Laid(FlatSurface(64), 7, world: world);

        await Assert.That(world.GetBlock(0, pad.MinY, 0).Id).IsEqualTo(Blocks.StainedClay);   // the floor stays
        for (var y = capture.MinY + 1; y < capture.MaxY; y++)
            await Assert.That(world.GetBlock(0, y, 0).Id).IsEqualTo(Blocks.Air);
    }
}
