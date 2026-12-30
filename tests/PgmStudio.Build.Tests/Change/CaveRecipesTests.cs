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

/// <summary>What a carve leaves standing, and where it hangs a ladder.</summary>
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
}
