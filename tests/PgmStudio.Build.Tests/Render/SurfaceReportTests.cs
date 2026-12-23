using PgmStudio.Build.Painting;
using PgmStudio.Build.Render;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Build.Tests.Render;

/// <summary>The surface read: ground material read once decoration, liquid and built structure
/// are set aside.</summary>
public sealed class SurfaceReportTests
{
    [Test]
    public async Task Read_keeps_open_ground_apart_over_mixed_ground_and_structure()
    {
        var world = new VoxelWorld();
        for (var x = 0; x < 3; x++)
            for (var z = 0; z < 2; z++)
                world.SetBlock(x, 5, z, Blocks.Stone);
        world.SetBlock(0, 6, 0, 5);   // a plank on top of one column — a built surface, not ground

        var result = SurfaceReport.Read(AnvilRegion.FromWorld(world));

        await Assert.That(result).IsNotNull();
        await Assert.That(result!.ColumnCount).IsEqualTo(6);
        // The planked column is built, so the ground-only material map holds the other five.
        await Assert.That(result.Ground.Count).IsEqualTo(5);
        await Assert.That(result.Ground.ContainsKey((0, 0))).IsFalse();
    }

    [Test]
    public async Task A_full_cube_no_family_names_is_counted_rather_than_silently_painted_magenta()
    {
        var world = new VoxelWorld();
        for (var x = 0; x < 2; x++)
            for (var z = 0; z < 2; z++)
                world.SetBlock(x, 5, z, Blocks.Stone);   // named by the "grey stone" family
        world.SetBlock(0, 5, 0, Blocks.Bedrock);         // a full cube no family claims, by design

        var result = SurfaceReport.Read(AnvilRegion.FromWorld(world));

        await Assert.That(result).IsNotNull();
        await Assert.That(result!.Unnamed.Count).IsEqualTo(1);
        await Assert.That(result.Unnamed[0].Name).IsEqualTo("Bedrock");
        await Assert.That(result.Unnamed[0].Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_board_entirely_within_the_vocabulary_reports_no_unnamed_blocks()
    {
        var world = new VoxelWorld();
        for (var x = 0; x < 2; x++)
            for (var z = 0; z < 2; z++)
                world.SetBlock(x, 5, z, Blocks.Stone);

        var result = SurfaceReport.Read(AnvilRegion.FromWorld(world));

        await Assert.That(result).IsNotNull();
        await Assert.That(result!.Unnamed).IsEmpty();
    }

    /// <summary>Every column carries the family of its open ground, or the word for what covers it.</summary>
    [Test]
    public async Task Parts_name_each_column_by_its_family_or_its_cover()
    {
        var world = new VoxelWorld();
        world.SetBlock(0, 5, 0, Blocks.Grass);
        world.SetBlock(1, 5, 0, Blocks.StoneBricks);
        world.SetBlock(1, 4, 0, Blocks.Stone);
        world.SetBlock(2, 4, 0, Blocks.Stone);
        world.SetBlock(2, 5, 0, Blocks.Water);

        var parts = SurfaceReport.Parts(world);

        await Assert.That(parts[(0, 0)]).IsEqualTo(BlockGroups.ToneOf(Blocks.Grass, 0)?.Name);
        await Assert.That(parts[(1, 0)]).IsEqualTo(SurfaceReport.Structure);
        await Assert.That(parts[(2, 0)]).IsEqualTo(SurfaceReport.UnderFluid);
    }
}
