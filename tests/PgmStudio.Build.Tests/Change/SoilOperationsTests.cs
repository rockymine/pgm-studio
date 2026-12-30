using PgmStudio.Build.Change;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>What grass becomes under the pieces of a built map.</summary>
public sealed class SoilOperationsTests
{
    private static readonly PieceId Ground = new(PieceKinds.Shape, "ground", 0), Rock = new(PieceKinds.Boulder, "rock", 0), Oak = new(PieceKinds.Tree, "oak", 0);

    [Test]
    [Arguments(Blocks.Stone, Blocks.Dirt)]
    [Arguments(Blocks.Log, Blocks.Dirt)]
    [Arguments(Blocks.Leaves, Blocks.Grass)]
    [Arguments(Blocks.SnowBlock, Blocks.Grass)]
    [Arguments(Blocks.OakFence, Blocks.Grass)]
    public async Task Grass_under_a_full_block_of_a_piece_becomes_dirt_and_stays_the_grounds(int over, int under)
    {
        var (world, log) = Laid(Ground, (0, 9, Blocks.Grass), (1, 9, Blocks.Grass));
        Lay(world, log, Rock, (0, 10, over));

        SoilOperations.Soil(world, log);

        await Assert.That((world.GetBlock(0, 9, 0).Id, world.GetBlock(1, 9, 0).Id)).IsEqualTo((under, Blocks.Grass));
        await Assert.That(log.BlockAt(0, 9, 0)!.Value.Piece).IsEqualTo(Ground);
    }

    [Test]
    public async Task Each_piece_on_grass_takes_one_step_that_only_colours()
    {
        var (world, log) = Laid(Ground, (0, 9, Blocks.Grass), (1, 9, Blocks.Grass), (2, 9, Blocks.Grass));
        Lay(world, log, Rock, (0, 10, Blocks.Stone), (1, 10, Blocks.Stone));
        Lay(world, log, Oak, (2, 10, Blocks.Log));
        var before = log.Steps.Count;

        var told = SoilOperations.Soil(world, log)!;

        await Assert.That(told.Severity).IsNull();
        await Assert.That(told.Message).StartsWith("3 blocks of grass");
        await Assert.That(told.Blocks!.Count).IsEqualTo(3);
        await Assert.That(told.SubjectIds).IsEquivalentTo(new[] { "rock", "oak" });
        var steps = log.Steps.Skip(before).ToList();
        await Assert.That(steps.Select(step => step.Piece)).IsEquivalentTo(new[] { Rock, Oak });
        await Assert.That(steps.All(step => step is { Operation: BuildOperations.Change, Laid.Count: 0, Removed.Count: 0, Coloured.Count: 1 })).IsTrue();
    }

    [Test]
    public async Task Grass_a_shape_buries_and_grass_a_piece_brings_stay()
    {
        var (world, log) = Laid(Ground, (0, 9, Blocks.Grass), (0, 10, Blocks.Stone), (1, 9, Blocks.Stone));
        Lay(world, log, Rock, (1, 10, Blocks.Grass), (1, 11, Blocks.Stone));

        await Assert.That(SoilOperations.Soil(world, log)).IsNull();
        await Assert.That((world.GetBlock(0, 9, 0).Id, world.GetBlock(1, 10, 0).Id)).IsEqualTo((Blocks.Grass, Blocks.Grass));
    }

    private static (VoxelWorld World, WorldProvenance Log) Laid(PieceId piece, params (int X, int Y, int Id)[] blocks)
    {
        var (world, log) = (new VoxelWorld(), new WorldProvenance());
        Lay(world, log, piece, blocks);
        return (world, log);
    }

    private static void Lay(VoxelWorld world, WorldProvenance log, PieceId piece, params (int X, int Y, int Id)[] blocks) =>
        Commit.Write(world, log, BuildOperations.Place, piece, [(null, [.. blocks.Select(block => new LaidBlock(block.X, block.Y, 0, block.Id, 0))])]);
}
