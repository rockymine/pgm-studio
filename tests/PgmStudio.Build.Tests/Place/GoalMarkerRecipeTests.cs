using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Markers;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.Minecraft;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Lay;
using PgmStudio.World;
using PgmStudio.Tests;

namespace PgmStudio.Build.Tests;

/// <summary>
/// The sky marker every goal carries: a small coloured cube floating clear of the build-height cap so it
/// stays legible and unreachable at once.
/// </summary>
public sealed class GoalMarkerRecipeTests
{
    [Test]
    public async Task Cube_is_a_solid_3x3x3_block_in_the_goals_colour()
    {
        var w = new VoxelWorld();
        Placer.Place(w, new WorldProvenance(), MarkerRecipe.Build(new("red")), new Placement(new Frame((10, 20)), new Height.Absolute(100)), RecordFixtures.Built);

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
    public async Task Stamps_nothing_when_the_marker_would_not_fit_under_the_world_ceiling()
    {
        var w = new VoxelWorld();
        Placer.Place(w, new WorldProvenance(), MarkerRecipe.Build(new("white")), new Placement(new Frame((0, 0)), new Height.Absolute(VoxelWorld.MaxHeight - 1)), RecordFixtures.Built);
        await Assert.That(w.GetBlock(0, VoxelWorld.MaxHeight - 1, 0).Id).IsEqualTo(Blocks.Air);
    }
}
