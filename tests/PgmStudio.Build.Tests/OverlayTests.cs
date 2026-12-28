using PgmStudio.Build.Masks;
using PgmStudio.Build.Place;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Overlay;
using PgmStudio.Build.Paint;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>What the one step of the overlays lays for any cover.</summary>
public sealed class OverlayTests
{
    private const int Top = 10;

    private static readonly Column Cell = (3, 4);

    private static VoxelWorld Ground(int soil, int data = 0)
    {
        var world = new VoxelWorld();
        for (var y = 0; y < Top - 1; y++) world.SetBlock(Cell.X, y, Cell.Z, Blocks.Stone, 0);
        world.SetBlock(Cell.X, Top - 1, Cell.Z, soil, data);
        return world;
    }

    private static WorldProvenance Lay(VoxelWorld world, Writes writes, params CoverEntry[] entries)
    {
        var log = new WorldProvenance();
        var piece = new Piece(new PieceId(PieceKinds.Snow, "alpine", 0), new Placement(default, Height.OnGround, writes));
        OverlayOperations.Lay(world, log, new GroundCover(piece, [Cell], new Dictionary<Column, int> { [Cell] = Top }, entries), new MaskSurroundings(world, (x, z) => (x, z)));
        return log;
    }

    private static CoverEntry Stack(int count, params Mask[] masks) => new(masks, _ => [.. Enumerable.Repeat<BlockState>(Blocks.Wool, count)]);

    private static int At(VoxelWorld world, int course) => world.GetBlock(Cell.X, course, Cell.Z).Id;

    [Test]
    public async Task A_cover_that_yields_ends_under_the_first_standing_block()
    {
        var world = Ground(Blocks.Grass);
        world.SetBlock(Cell.X, Top + 2, Cell.Z, Blocks.Planks, 0);
        var log = Lay(world, Writes.Yield, Stack(4));

        await Assert.That(new[] { Top - 1, Top, Top + 1, Top + 2, Top + 3 }.Select(course => At(world, course)))
            .IsEquivalentTo([Blocks.Grass, Blocks.Wool, Blocks.Wool, Blocks.Planks, Blocks.Air], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(log.BlockAt(Cell.X, Top, Cell.Z)?.Piece.Kind).IsEqualTo(PieceKinds.Snow);
    }

    [Test]
    public async Task A_cover_that_replaces_goes_down_from_the_top_course()
    {
        var world = Ground(Blocks.Grass);
        Lay(world, Writes.Replace, Stack(2));

        await Assert.That(new[] { Top - 3, Top - 2, Top - 1, Top }.Select(course => At(world, course)))
            .IsEquivalentTo([Blocks.Stone, Blocks.Wool, Blocks.Wool, Blocks.Air], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task The_first_entry_whose_masks_hold_is_laid_and_none_after_it()
    {
        var world = Ground(Blocks.Sand);
        var grass = new CoverEntry([new BlockMask([(Blocks.Grass, null)], Side: MaskSides.Below)], _ => [Blocks.LilyPad]);
        Lay(world, Writes.Yield, grass, Stack(1), Stack(3));

        await Assert.That(new[] { Top, Top + 1 }.Select(course => At(world, course))).IsEquivalentTo([Blocks.Wool, Blocks.Air], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_cover_whose_own_masks_do_not_hold_lays_none_of_its_entries()
    {
        var world = Ground(Blocks.Grass);
        var piece = new Piece(new PieceId(PieceKinds.Snow, "alpine", 0), new Placement(default, Height.OnGround, Writes.Yield));
        var cover = new GroundCover(piece, [Cell], new Dictionary<Column, int> { [Cell] = Top }, [Stack(1)]) { Masks = [new OwnerMask([PieceKinds.Shape], Below: true)] };
        OverlayOperations.Lay(world, new WorldProvenance(), cover, new MaskSurroundings(world, (x, z) => (x, z)));

        await Assert.That(At(world, Top)).IsEqualTo(Blocks.Air);
    }
}
