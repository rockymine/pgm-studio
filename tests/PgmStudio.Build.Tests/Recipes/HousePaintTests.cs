using PgmStudio.Build.Lay;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

/// <summary>A house is built in oak, and its paint lays every other material over it.</summary>
public sealed class HousePaintTests
{
    private const int FloorY = 65;

    private static readonly int[] Oak =
        [Blocks.Air, Blocks.Planks, Blocks.Log, Blocks.OakStairs, Blocks.WoodenSlab, Blocks.GlassPane, Blocks.OakFence, Blocks.OakDoor, Blocks.Ladder];

    private static readonly HouseStyle Whole = new()
    {
        Foundation = new Foundation { Depth = 2, Footing = true },
        Beams = 1,
        Storeys = [new Storey { Clear = 3, Windows = WindowStyle.Glazed }, new Storey { Clear = 3, Windows = WindowStyle.Glazed }],
        Doorway = new Doorway { Door = DoorMaterial.OakDoor },
        Porch = new PorchStyle { Depth = 3, Edge = Side.North },
        Roof = new RoofStyle { Form = RoofForm.Gable, Laid = RoofLaid.Stairs, RidgeCap = true, GableWindows = WindowStyle.Lattice },
    };

    private static readonly PaintRuleJson[] Stone =
    [
        LaidHouse.Paint(new SolidMaterial(Blocks.Cobblestone), StampParts.Foundation, StampParts.Floor),
        LaidHouse.Paint(new SolidMaterial(Blocks.Gravel), StampParts.Footing),
        LaidHouse.Paint(new SolidMaterial(Blocks.StoneBricks), StampParts.Wall, StampParts.Gable, StampParts.Roof, StampParts.GableWindow),
        LaidHouse.Paint(new SolidMaterial(Blocks.Bricks), StampParts.Verge),
        LaidHouse.Paint(new SolidMaterial(Blocks.QuartzBlock), StampParts.Head),
        LaidHouse.Paint(new SolidMaterial(Blocks.Log, 1), StampParts.Beam, StampParts.Post, StampParts.PorchPost),
        LaidHouse.Paint(new SolidMaterial(Blocks.StainedGlassPane, 3), StampParts.Window),
        LaidHouse.Paint(new SolidMaterial(Blocks.SpruceFence), StampParts.Rail),
        LaidHouse.Paint(new SolidMaterial(Blocks.SpruceDoor), StampParts.Door),
    ];

    private static readonly BuildingPlan Plan = new(ColumnRect.FromSize(0, 0, 13, 13));

    private static (VoxelWorld World, Dictionary<BlockPlace, (string Part, BlockState Oak)> Laid) Built(HouseStyle style, params PaintRuleJson[] paint)
    {
        var world = new VoxelWorld();
        var house = LaidHouse.Into(world, Plan, FloorY, style, paint: paint);
        return (world, house.Walk(default).SelectMany(owned => owned.Part.Blocks, (owned, block) => (owned.Part.Name, block))
            .ToDictionary(laid => new BlockPlace(laid.block.X, laid.block.Y, laid.block.Z), laid => (laid.Name, new BlockState(laid.block.Id, laid.block.Data))));
    }

    [Test]
    public async Task The_recipe_lays_oak_whatever_the_paint_states()
    {
        var (_, laid) = Built(Whole, Stone);

        await Assert.That(laid.Values.Select(block => block.Oak.Id).Except(Oak)).IsEmpty();
        await Assert.That(laid.Values.Where(block => block.Oak.Id == Blocks.Planks).All(block => block.Oak.Data == 0)).IsTrue();
    }

    [Test]
    public async Task A_painted_block_keeps_its_kind_and_the_way_it_lies()
    {
        var (world, laid) = Built(Whole, Stone);
        foreach (var (kind, lie) in new (BlockTag, int)[]
        {
            (BlockTag.Stair, 15), (BlockTag.Slab, Blocks.SlabUpperHalf), (BlockTag.Log, 12), (BlockTag.Pane, 0), (BlockTag.Fence, 0), (BlockTag.Door, 15),
        })
        {
            var built = laid.Where(block => Blocks.Is(block.Value.Oak.Id, block.Value.Oak.Data, kind)).ToList();
            await Assert.That(built).IsNotEmpty().Because($"the house has a {kind}");
            foreach (var (at, (part, oak)) in built)
            {
                var (id, data) = world.GetBlock(at.X, at.Y, at.Z);
                await Assert.That(Blocks.Is(id, data, kind)).IsTrue().Because($"{part} at {at}");
                await Assert.That(data & lie).IsEqualTo(oak.Data & lie);
            }
        }
    }

    [Test]
    [Arguments(StampParts.Beam, Blocks.Log)]
    [Arguments(StampParts.Window, Blocks.StainedGlassPane)]
    [Arguments(StampParts.Rail, Blocks.SpruceFence)]
    [Arguments(StampParts.Door, Blocks.SpruceDoor)]
    public async Task A_beam_a_pane_a_rail_and_a_door_take_the_block_stated_for_them(string part, int block)
    {
        var (world, laid) = Built(Whole, Stone);

        await Assert.That(laid.Where(entry => entry.Value.Part == part && !entry.Value.Oak.IsAir).Select(entry => world.GetBlock(entry.Key.X, entry.Key.Y, entry.Key.Z).Id).Distinct())
            .IsEquivalentTo([block]);
    }

    [Test]
    public async Task A_height_in_a_paint_counts_from_the_floor_of_the_house()
    {
        var (world, laid) = Built(Whole, LaidHouse.Paint(new SolidMaterial(Blocks.Bricks), 1, 2, StampParts.Wall));
        var walls = laid.Where(entry => entry.Value.Part == StampParts.Wall).ToList();

        await Assert.That(walls.Where(entry => world.GetBlock(entry.Key.X, entry.Key.Y, entry.Key.Z).Id == Blocks.Bricks).Select(entry => entry.Key.Y - FloorY).Distinct()).IsEquivalentTo([1, 2]);
        await Assert.That(walls.Any(entry => entry.Key.Y > FloorY + 2)).IsTrue();
    }

    [Test]
    public async Task A_paint_of_air_opens_the_wall()
    {
        var open = new WallRunMaterial([new WallStripe(new SolidMaterial(Blocks.Bricks), 2), new WallStripe(new SolidMaterial(Blocks.Air), 1)]);
        var (world, laid) = Built(new HouseStyle(), LaidHouse.Paint(open, StampParts.Wall));

        await Assert.That(laid.Where(entry => entry.Value.Part == StampParts.Wall).Select(entry => world.GetBlock(entry.Key.X, entry.Key.Y, entry.Key.Z).Id).Distinct()).IsEquivalentTo([Blocks.Air, Blocks.Bricks]);
    }

    [Test]
    [Arguments(Blocks.CobblestoneWall)]
    [Arguments(Blocks.IronBars)]
    [Arguments(Blocks.GlassPane)]
    public async Task A_rail_takes_any_block_as_thin_as_a_fence(int rail)
    {
        var (world, laid) = Built(Whole, [.. Stone, LaidHouse.Paint(new SolidMaterial(rail), 0, null, StampParts.Rail)]);

        await Assert.That(laid.Where(entry => entry.Value.Part == StampParts.Rail).Select(entry => world.GetBlock(entry.Key.X, entry.Key.Y, entry.Key.Z).Id).Distinct()).IsEquivalentTo([rail]);
    }

    [Test]
    public async Task The_paint_of_a_house_is_one_kind_of_step_of_the_build()
    {
        var record = LaidHouse.Record(Plan, FloorY, Whole, [Stone[0]]);

        await Assert.That(record.Steps.Count(step => step.Operation == BuildOperations.Paint)).IsEqualTo(1);
    }

    [Test]
    public async Task A_house_without_a_paint_stands_in_oak()
    {
        var (world, laid) = Built(Whole);

        await Assert.That(laid.Keys.Select(at => world.GetBlock(at.X, at.Y, at.Z).Id).Except(Oak)).IsEmpty();
    }
}
