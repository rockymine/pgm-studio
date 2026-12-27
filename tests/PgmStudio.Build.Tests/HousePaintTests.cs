using PgmStudio.Build.Lay;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

/// <summary>A house is built in oak, and its paint lays every material of its style over it.</summary>
public sealed class HousePaintTests
{
    private const int FloorY = 65;

    private static readonly int[] Oak =
        [Blocks.Air, Blocks.Planks, Blocks.Log, Blocks.OakStairs, Blocks.WoodenSlab, Blocks.GlassPane, Blocks.OakFence, Blocks.OakDoor, Blocks.Ladder];

    private static readonly HouseStyle Stone = new()
    {
        Foundation = new Foundation { Plate = RoomPart.Of(new SolidMaterial(Blocks.Cobblestone), 2), Footing = new SolidMaterial(Blocks.Gravel) },
        Wall = RoomPart.Of(new SolidMaterial(Blocks.StoneBricks), 5),
        Post = new SolidMaterial(Blocks.QuartzBlock),
        Beams = new BeamStyle { Block = Blocks.Log, Data = 1, Reach = 1 },
        Storeys = [new Storey { Clear = 3 }, new Storey { Clear = 3 }],
        Windows = WindowStyle.Glazed with { Block = Blocks.StainedGlassPane, Data = 3 },
        Doorway = new Doorway { Door = DoorMaterial.SpruceDoor },
        Porch = new PorchStyle { Depth = 3, Edge = Side.North, RailBlock = Blocks.SpruceFence },
        Roof = new RoofStyle
        {
            Form = RoofForm.Gable, Stair = Blocks.StoneBrickStairs, RidgeCap = true, Body = new SolidMaterial(Blocks.StoneBricks),
            Verge = new SolidMaterial(Blocks.Bricks), GableWindows = WindowStyle.Lattice,
        },
    };

    private static readonly BuildingPlan Plan = new(ColumnRect.FromSize(0, 0, 13, 13));

    private static (VoxelWorld World, Dictionary<BlockPlace, (string Part, BlockState Oak)> Laid) Built(HouseStyle style)
    {
        var world = new VoxelWorld();
        var house = LaidHouse.Into(world, Plan, FloorY, style);
        return (world, house.Walk(default).SelectMany(owned => owned.Part.Blocks, (owned, block) => (owned.Part.Name, block))
            .ToDictionary(laid => new BlockPlace(laid.block.X, laid.block.Y, laid.block.Z), laid => (laid.Name, new BlockState(laid.block.Id, laid.block.Data))));
    }

    [Test]
    public async Task The_recipe_lays_oak_whatever_the_style_states()
    {
        var (_, laid) = Built(Stone);

        await Assert.That(laid.Values.Select(block => block.Oak.Id).Except(Oak)).IsEmpty();
        await Assert.That(laid.Values.Where(block => block.Oak.Id == Blocks.Planks).All(block => block.Oak.Data == 0)).IsTrue();
    }

    [Test]
    public async Task A_painted_block_keeps_its_kind_and_the_way_it_lies()
    {
        var (world, laid) = Built(Stone);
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
    public async Task A_beam_a_pane_a_rail_and_a_door_take_the_block_the_style_names(string part, int block)
    {
        var (world, laid) = Built(Stone);

        await Assert.That(laid.Where(entry => entry.Value.Part == part && !entry.Value.Oak.IsAir).Select(entry => world.GetBlock(entry.Key.X, entry.Key.Y, entry.Key.Z).Id).Distinct())
            .IsEquivalentTo([block]);
    }

    [Test]
    public async Task Courses_of_one_material_are_one_rule()
    {
        var rules = HousePaint.Of(new HouseStyle { Wall = RoomPart.Of(new SolidMaterial(Blocks.Bricks), 5), Post = null });
        var walls = rules.Where(rule => rule.Masks![0].Parts!.Contains(StampParts.Wall)).ToList();

        await Assert.That(walls.Select(rule => (rule.Masks![1].From, rule.Masks[1].To))).IsEquivalentTo(new (double?, double?)[] { (1, 5) });
        await Assert.That(rules.Select(rule => rule.Id).Distinct().Count()).IsEqualTo(rules.Count);
    }

    [Test]
    public async Task Where_a_wall_material_answers_air_the_wall_is_open()
    {
        var open = new WallRunMaterial([new WallStripe(new SolidMaterial(Blocks.Bricks), 2), new WallStripe(new SolidMaterial(Blocks.Air), 1)]);
        var (world, laid) = Built(new HouseStyle { Wall = RoomPart.Of(open, 5), Post = null });

        await Assert.That(laid.Where(entry => entry.Value.Part == StampParts.Wall).Select(entry => world.GetBlock(entry.Key.X, entry.Key.Y, entry.Key.Z).Id).Distinct()).IsEquivalentTo([Blocks.Bricks]);
        await Assert.That(Plan.Walls.Any(at => world.GetBlock(at.X, FloorY + 5, at.Z).Id == Blocks.Air)).IsTrue();
    }

    [Test]
    public async Task The_fill_of_a_door_head_stays_a_block_over_a_door_that_opens()
    {
        var head = new DoorHeadStyle { Form = DoorHeadForm.Arched, Fill = DoorHeadFill.Solid, FillBlock = Blocks.Bricks };
        var (world, laid) = Built(Stone with { Doorway = new Doorway { Door = DoorMaterial.SpruceDoor, Head = head, Width = 3, Height = 4 } });

        await Assert.That(laid.Where(entry => entry.Value is { Part: StampParts.Door, Oak.Id: Blocks.Planks }).Select(entry => world.GetBlock(entry.Key.X, entry.Key.Y, entry.Key.Z).Id).Distinct())
            .IsEquivalentTo([Blocks.Bricks]);
    }

    [Test]
    [Arguments(Blocks.CobblestoneWall)]
    [Arguments(Blocks.IronBars)]
    [Arguments(Blocks.GlassPane)]
    public async Task A_rail_is_the_block_the_porch_states(int rail)
    {
        var (world, laid) = Built(Stone with { Porch = Stone.Porch! with { RailBlock = rail } });

        await Assert.That(laid.Where(entry => entry.Value.Part == StampParts.Rail).Select(entry => world.GetBlock(entry.Key.X, entry.Key.Y, entry.Key.Z).Id).Distinct()).IsEquivalentTo([rail]);
    }

    [Test]
    public async Task The_edge_of_a_canopy_with_its_own_material_never_takes_the_edge_of_the_roof()
    {
        var (world, laid) = Built(Stone with { Porch = Stone.Porch! with { Canopy = new SolidMaterial(Blocks.Wool) } });

        await Assert.That(laid.Where(entry => entry.Value is { Part: StampParts.CanopyVerge, Oak.Id: Blocks.OakStairs }).Select(entry => world.GetBlock(entry.Key.X, entry.Key.Y, entry.Key.Z).Id).Distinct())
            .IsEquivalentTo([Blocks.StoneBrickStairs]);
    }

    [Test]
    public async Task The_materials_of_a_style_are_one_step_of_the_build()
    {
        var record = LaidHouse.Record(Plan, FloorY, Stone);

        await Assert.That(record.Steps.Count(step => step.Operation == BuildOperations.Paint)).IsEqualTo(1);
    }
}
