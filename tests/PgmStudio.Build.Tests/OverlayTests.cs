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

/// <summary>What the one step of the overlays lays for any cover, and where flora grows.</summary>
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
        var piece = new Piece(new PieceId(PieceKinds.Flora, "meadow", 0), new Placement(default, Height.OnGround, writes));
        OverlayOperations.Lay(world, log, new GroundCover(piece, [Cell], new Dictionary<Column, int> { [Cell] = Top }, entries), new MaskSurroundings(world, (x, z) => (x, z)));
        return log;
    }

    private static CoverEntry Stack(int count, params Mask[] masks) => new(masks, _ => [.. Enumerable.Repeat<BlockState>(Blocks.Wool, count)]);

    private static int At(VoxelWorld world, int course) => world.GetBlock(Cell.X, course, Cell.Z).Id;

    private static void Grow(VoxelWorld world, FloraSpec flora) =>
        Lay(world, Writes.Yield, [.. FloraOverlay.Entries(flora, 7, new CellsMask(new HashSet<Column> { Cell }))]);

    [Test]
    public async Task A_cover_that_yields_ends_under_the_first_standing_block()
    {
        var world = Ground(Blocks.Grass);
        world.SetBlock(Cell.X, Top + 2, Cell.Z, Blocks.Planks, 0);
        var log = Lay(world, Writes.Yield, Stack(4));

        await Assert.That(new[] { Top - 1, Top, Top + 1, Top + 2, Top + 3 }.Select(course => At(world, course)))
            .IsEquivalentTo([Blocks.Grass, Blocks.Wool, Blocks.Wool, Blocks.Planks, Blocks.Air], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(log.BlockAt(Cell.X, Top, Cell.Z)?.Piece.Kind).IsEqualTo(PieceKinds.Flora);
    }

    [Test]
    public async Task A_whole_cover_without_room_for_every_course_lays_nothing()
    {
        var world = Ground(Blocks.Grass);
        world.SetBlock(Cell.X, Top + 1, Cell.Z, Blocks.Planks, 0);
        Lay(world, Writes.Yield, Stack(2) with { Whole = true });

        await Assert.That(At(world, Top)).IsEqualTo(Blocks.Air);
        await Assert.That(At(world, Top + 1)).IsEqualTo(Blocks.Planks);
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
        Lay(world, Writes.Yield, grass, Stack(1) with { Carried = [new BlockMask([(Blocks.Stone, null)])] }, Stack(1));

        await Assert.That(At(world, Top)).IsEqualTo(Blocks.Air).Because("the second entry is the one laid and its course finds no stone");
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

    [Test]
    public async Task Ferns_and_grass_grow_on_grass_and_dirt_and_never_on_sand_or_stone()
    {
        foreach (var (soil, plant) in new[] { (Blocks.Grass, Blocks.TallGrass), (Blocks.Dirt, Blocks.TallGrass), (Blocks.Sand, Blocks.Air), (Blocks.Stone, Blocks.Air), (Blocks.Mycelium, Blocks.Air) })
        {
            var world = Ground(soil);
            Grow(world, new FloraSpec(Coverage: 1, FernShare: 1, FlowerShare: 0));
            await Assert.That(At(world, Top)).IsEqualTo(plant);
        }
    }

    [Test]
    public async Task A_lily_pad_lies_on_the_surface_of_still_water()
    {
        var world = Ground(Blocks.Dirt);
        world.SetBlock(Cell.X, Top, Cell.Z, Blocks.StationaryWater, 0);
        world.SetBlock(Cell.X, Top + 1, Cell.Z, Blocks.StationaryWater, 0);
        Grow(world, new FloraSpec(Coverage: 1, LilyShare: 1));

        await Assert.That(At(world, Top + 2)).IsEqualTo(Blocks.LilyPad);
    }

    [Test]
    public async Task A_tall_plant_keeps_off_the_ground_of_a_goal_and_is_two_blocks_high_elsewhere()
    {
        var tall = new FloraSpec(Coverage: 1, FernShare: 0, FlowerShare: 0, TallShare: 1);
        var (open, goal) = (Ground(Blocks.Grass), Ground(Blocks.Grass));
        Grow(open, tall);
        Lay(goal, Writes.Yield, [.. FloraOverlay.Entries(tall, 7, new CellsMask(new HashSet<Column>()))]);

        await Assert.That(open.GetBlock(Cell.X, Top + 1, Cell.Z)).IsEqualTo((Blocks.DoublePlant, DressingPalette.DoublePlantUpper));
        await Assert.That(At(goal, Top)).IsEqualTo(Blocks.Air);
    }
}
