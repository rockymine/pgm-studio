using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.Minecraft;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Stamping;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>
/// The sky marker every goal carries: a small coloured cube floating clear of the build-height cap so it
/// stays legible and unreachable at once.
/// </summary>
public sealed class GoalMarkerStamperTests
{
    [Test]
    public async Task Cube_is_a_solid_3x3x3_block_in_the_goals_colour()
    {
        var w = new VoxelWorld();
        Placer.Place(w, new WorldProvenance(), GoalMarkerStamper.Marker(14), new Placement(new Frame((10, 20)), new Height.Absolute(100)), GoalMarkerStamper.OwnerOf(new PieceId(PieceKinds.WoolRoom, "w1", 0)));

        var count = 0;
        for (var x = 9; x <= 11; x++)
        for (var y = 100; y <= 102; y++)
        for (var z = 19; z <= 21; z++)
            if (w.GetBlock(x, y, z).Id == Blocks.Wool) count++;
        await Assert.That(count).IsEqualTo(27);
        await Assert.That(w.GetBlock(10, 101, 20)).IsEqualTo((Blocks.Wool, 14));   // centre block, red

        // Nothing lands outside the 3×3×3 footprint.
        await Assert.That(w.GetBlock(12, 101, 20).Id).IsEqualTo(Blocks.Air);
        await Assert.That(w.GetBlock(10, 103, 20).Id).IsEqualTo(Blocks.Air);
        await Assert.That(w.GetBlock(10, 99, 20).Id).IsEqualTo(Blocks.Air);
    }

    [Test]
    public async Task A_marker_is_claimed_by_a_marker_of_its_goal()
    {
        var w = new VoxelWorld();
        var record = new WorldProvenance();
        var goal = new PieceId(PieceKinds.WoolRoom, "w1", 1);
        Placer.Place(w, record, GoalMarkerStamper.Marker(11), new Placement(new Frame((0, 0)), new Height.Absolute(50)), GoalMarkerStamper.OwnerOf(goal));

        var placed = record.ColumnsOf([new PieceId(GoalMarkerStamper.Kind, "woolRoom:w1", 1)]);
        await Assert.That(placed.Single().Cells.Count).IsEqualTo(9);
        await Assert.That(record.ColumnsOf([goal]).Count).IsEqualTo(0);
    }

    [Test]
    public async Task Stamps_nothing_when_the_marker_would_not_fit_under_the_world_ceiling()
    {
        var w = new VoxelWorld();
        Placer.Place(w, new WorldProvenance(), GoalMarkerStamper.Marker(0), new Placement(new Frame((0, 0)), new Height.Absolute(VoxelWorld.MaxHeight - 1)), GoalMarkerStamper.OwnerOf(new PieceId(PieceKinds.WoolRoom, "w1", 0)));
        await Assert.That(w.GetBlock(0, VoxelWorld.MaxHeight - 1, 0).Id).IsEqualTo(Blocks.Air);
    }
}
