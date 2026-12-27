using PgmStudio.Build.Masks;
using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Caves;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Brushes;
using PgmStudio.Build.Paint;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>What a carve leaves standing, and what the dressing of a cave does to the ground round it.</summary>
public sealed class CaveRecipesTests
{
    private const int Top = 20, Floor = 8;
    private static readonly Piece Pit = new(new PieceId(PieceKinds.Carve, "pit", 0), new Placement(default, new Height.Absolute(0)));

    private static VoxelWorld Ground(Action<VoxelWorld>? change = null)
    {
        var world = new VoxelWorld();
        foreach (var (x, y, z) in new BlockCuboid(-12, 1, -12, 13, Top, 13).Blocks()) world.SetBlock(x, y, z, Blocks.Stone);
        change?.Invoke(world);
        return world;
    }

    private static Stamp Shaft(int floor = Floor)
    {
        var area = MaskArea.Of(Shape.Polygon([[2, 2], [6, 2], [6, 6], [2, 6]]));
        var carve = new CarveSpec { Op = CarveOp.Shaft, Areas = [new CarveArea(area, [0])], Floor = floor };
        return CarveRecipe.Build(new CarveSettings(carve, [area], new CarveGround((_, _) => Top)));
    }

    private static WorldProvenance Lay(VoxelWorld world, Stamp stamp, Piece piece, Func<BlockPlace, bool>? held = null)
    {
        var record = new WorldProvenance();
        Placer.Place(world, record, stamp, piece, operation: BuildOperations.Change, around: new MaskSurroundings(world, Fold.None.Canonical, held));
        return record;
    }

    [Test]
    public async Task A_carve_leaves_water_what_lies_under_it_bedrock_and_every_held_block()
    {
        var world = Ground(world =>
        {
            world.SetBlock(3, 12, 3, Blocks.Water);
            world.SetBlock(4, 12, 3, Blocks.Lava);
            world.SetBlock(3, 12, 4, Blocks.Bedrock);
        });
        Lay(world, Shaft(), Pit, at => at == new BlockPlace(4, 15, 4));

        await Assert.That(world.GetBlock(3, 12, 3).Id).IsEqualTo(Blocks.Water);
        await Assert.That(world.GetBlock(3, 11, 3).Id).IsEqualTo(Blocks.Stone).Because("it carries the water");
        await Assert.That(world.GetBlock(3, 10, 3).Id).IsEqualTo(Blocks.Air);
        await Assert.That(world.GetBlock(4, 12, 3).Id).IsEqualTo(Blocks.Lava);
        await Assert.That(world.GetBlock(4, 11, 3).Id).IsEqualTo(Blocks.Air).Because("only water keeps the block under it");
        await Assert.That(world.GetBlock(3, 12, 4).Id).IsEqualTo(Blocks.Bedrock);
        await Assert.That(world.GetBlock(4, 15, 4).Id).IsEqualTo(Blocks.Stone);
        await Assert.That(world.GetBlock(4, 14, 4).Id).IsEqualTo(Blocks.Air);
    }

    [Test]
    [Arguments(Turn.None)]
    [Arguments(Turn.Clockwise)]
    [Arguments(Turn.FlipZ)]
    [Arguments(Turn.Transpose)]
    public async Task A_ladder_hangs_only_where_the_wall_behind_it_stands(Turn turn)
    {
        var frame = new Frame(default, turn);
        var wall = Side.South.Turned(turn);
        var (stepX, stepZ) = wall.Outward();
        var gap = frame.ToMap(new Column(4, 6));
        var world = Ground(world => world.SetBlock(gap.X, 14, gap.Z, Blocks.Air));
        Lay(world, Shaft(), Pit with { Placement = Pit.Placement with { Frame = frame } });

        var ladder = new Column(gap.X - stepX, gap.Z - stepZ);
        var hung = Enumerable.Range(Floor, Top - Floor).Where(y => world.GetBlock(ladder.X, y, ladder.Z).Id == Blocks.Ladder).ToList();
        await Assert.That(hung).IsEquivalentTo(Enumerable.Range(Floor, Top - Floor).Except([14]));
        await Assert.That(world.GetBlock(ladder.X, Floor, ladder.Z).Data).IsEqualTo(BlockGeometry.Fronting(wall.Opposite()));
    }

    [Test]
    public async Task A_carve_never_opens_the_lowest_course()
    {
        var world = Ground(world => { foreach (var (x, y, z) in new BlockCuboid(-12, 0, -12, 13, 1, 13).Blocks()) world.SetBlock(x, y, z, Blocks.Stone); });
        Lay(world, Shaft(floor: -3), Pit);

        await Assert.That(world.GetBlock(3, 0, 3).Id).IsEqualTo(Blocks.Stone);
        await Assert.That(world.GetBlock(3, 1, 3).Id).IsEqualTo(Blocks.Air);
    }

    private const int CaveFloor = 6, CaveTop = 11;
    private static readonly ColumnRect Cells = new(-10, -10, 10, 10);

    private static (VoxelWorld World, WorldProvenance Record) Cave(int seed, Func<int, int, Column>? sampleOf = null, Frame frame = default, bool stands = true)
    {
        var world = Ground(world =>
        {
            foreach (var (x, y, z) in Cells.Box(CaveFloor, CaveTop - 1).Blocks()) world.SetBlock(x, y, z, Blocks.Air);
        });
        var runs = Columns.Of(Cells).Select(at => new CaveRun(at, CaveFloor, CaveTop, stands, Roofed: true, FreeUnder: 0)).ToList();
        var stamp = CaveDressingRecipe.Build(new CaveDressingSettings(seed, runs, sampleOf ?? ((x, z) => new Column(x, z))));
        return (world, Lay(world, stamp, new Piece(new PieceId(PieceKinds.CaveDressing, "pit", 0), new Placement(frame, new Height.Absolute(0)), Pit.Id)));
    }

    [Test]
    public async Task A_dressed_cave_has_a_floor_of_its_own_ore_in_its_walls_and_stalactites()
    {
        var (world, record) = Cave(3);
        IEnumerable<int> Ids(int from, int to) => Cells.Box(from, to - 1).Blocks().Select(at => world.GetBlock(at.X, at.Y, at.Z).Id);

        await Assert.That(Ids(CaveFloor - 1, CaveFloor).Distinct().Except([Blocks.Gravel, Blocks.Stone, Blocks.Clay, Blocks.Cobblestone])).IsEmpty();
        await Assert.That(world.GetBlock(0, CaveFloor - 1, 0)).IsNotEqualTo((Blocks.Stone, 0));
        await Assert.That(Ids(CaveTop, CaveTop + 1).Any(id => id is Blocks.CoalOre or Blocks.IronOre)).IsTrue();
        await Assert.That(Ids(CaveFloor, CaveTop).Any(id => id == Blocks.CobblestoneWall)).IsTrue();
        await Assert.That(record.Steps.Single().Coloured.Select(part => part.Name!).Distinct()).IsEquivalentTo(new[] { StampParts.Floor, StampParts.Ore });
    }

    [Test]
    public async Task A_cave_floor_grows_mushrooms_under_a_roof_and_carries_loose_blocks_under_the_sky()
    {
        IReadOnlyList<LaidBlock> On(string name, bool roofed)
        {
            var runs = Columns.Of(new ColumnRect(0, 0, 100, 100)).Select(at => new CaveRun(at, CaveFloor, CaveTop, Stands: true, roofed, FreeUnder: 0)).ToList();
            return CaveDressingRecipe.Build(new CaveDressingSettings(3, runs, (x, z) => new Column(x, z))).Parts.OfType<StampPart>()
                .Single(part => part.Name == name).Blocks;
        }

        await Assert.That(On(StampParts.Mushrooms, roofed: true).Count).IsGreaterThan(80);
        await Assert.That(On(StampParts.Mushrooms, roofed: true).All(block => block.Y == CaveFloor && (block.Id is Blocks.BrownMushroom or Blocks.RedMushroom))).IsTrue();
        await Assert.That(On(StampParts.Loose, roofed: true)).IsEmpty();
        await Assert.That(On(StampParts.Mushrooms, roofed: false)).IsEmpty().Because("a mushroom in daylight breaks off");
        await Assert.That(On(StampParts.Loose, roofed: false).Count).IsGreaterThan(80);
    }

    [Test]
    public async Task Nothing_that_hangs_or_lies_in_a_cave_takes_its_headroom()
    {
        for (var seed = 1; seed <= 12; seed++)
        {
            var (world, _) = Cave(seed);
            var shut = Columns.Of(Cells).Where(at => Enumerable.Range(CaveFloor, CaveTop - CaveFloor)
                .Count(y => world.GetBlock(at.X, y, at.Z).Id == Blocks.Air) < Walk.Headroom).ToList();
            await Assert.That(shut).IsEmpty();
        }
    }

    [Test]
    public async Task A_floor_the_dressing_may_not_touch_stays_and_carries_nothing()
    {
        var (world, _) = Cave(3, stands: false);

        await Assert.That(Cells.Box(CaveFloor - 1, CaveFloor - 1).Blocks().All(at => world.GetBlock(at.X, at.Y, at.Z) == (Blocks.Stone, 0))).IsTrue();
    }

    [Test]
    public async Task The_copies_of_a_cave_are_dressed_alike()
    {
        var fold = new Fold(FoldMode.Rot180);
        var (drawn, _) = Cave(5, fold.Canonical);
        var (copy, _) = Cave(5, (x, z) => fold.Frames[1].ToMap(new Column(x, z)) is var at ? fold.Canonical(at.X, at.Z) : default, fold.Frames[1]);
        var differing = Cells.Box(1, Top - 1).Blocks()
            .Where(at => fold.ImageCell(at.X, at.Z, 1) is var image && drawn.GetBlock(at.X, at.Y, at.Z) != copy.GetBlock(image.X, at.Y, image.Z)).ToList();

        await Assert.That(differing).IsEmpty();
    }
}
