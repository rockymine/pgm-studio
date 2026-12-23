using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Houses;
using PgmStudio.Build.Painting;
using PgmStudio.Build.Stamping;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>A stamped house names the part each of its blocks belongs to, and the record keeps the names under the house's own.</summary>
public sealed class HousePartsTests
{
    private const int FloorY = 64;

    private static readonly PieceId Hall = new(PieceKinds.House, "hall", 0);

    // Every part in a block of its own, so a block says which part it should be under.
    private static readonly HouseStyle Whole = new()
    {
        Foundation = new Foundation
        {
            Plate = RoomPart.Of(new SolidMaterial(Blocks.Cobblestone), 1),
            Surface = new FloorSurface { Field = new SolidMaterial(Blocks.Wool) },
        },
        Wall = RoomPart.Of(new SolidMaterial(Blocks.Planks), 4),
        Post = new SolidMaterial(Blocks.Log),
        Beams = new BeamStyle { Block = Blocks.Log, Reach = 1 },
        Storeys = [new Storey { Clear = 3 }, new Storey { Clear = 3, Deck = new SolidMaterial(Blocks.Wool) }],
        Windows = WindowStyle.Glazed,
        Doorway = new Doorway { Door = DoorMaterial.OakDoor },
        Porch = new PorchStyle { Depth = 3, Edge = Side.North, RailBlock = Blocks.OakFence },
        Roof = new RoofStyle
        {
            Form = RoofForm.Gable, Body = new SolidMaterial(Blocks.Bricks), Verge = new SolidMaterial(Blocks.Bricks),
            Gable = new SolidMaterial(Blocks.Sandstone),
        },
    };

    private static (VoxelWorld World, StampedHouse House) Stamped(HouseStyle style)
    {
        var world = new VoxelWorld();
        return (world, HouseStamper.Stamp(world, new BuildingPlan(ColumnRect.FromSize(0, 0, 13, 13)), FloorY, style));
    }

    [Test]
    public async Task Each_block_stands_under_one_part_and_no_block_is_left_out()
    {
        var (world, house) = Stamped(Whole);
        var blocks = house.Stamp.Walk(Hall).SelectMany(owned => owned.Part.Blocks).ToList();

        await Assert.That(blocks.Select(block => (block.X, block.Y, block.Z)).Distinct().Count()).IsEqualTo(blocks.Count);
        await Assert.That(blocks.All(block => world.GetBlock(block.X, block.Y, block.Z) == (block.Id, block.Data))).IsTrue();
        var standing = world.Chunks.Keys.SelectMany(chunk => ColumnRect.FromSize(chunk.Cx * 16, chunk.Cz * 16, 16, 16).Cells())
            .Sum(cell => Enumerable.Range(0, VoxelWorld.MaxHeight).Count(y => world.GetBlock(cell.X, y, cell.Z).Id != Blocks.Air));
        await Assert.That(blocks.Count(block => block.Id != Blocks.Air)).IsEqualTo(standing);
    }

    [Test]
    [Arguments(StampParts.Foundation, Blocks.Cobblestone)]
    [Arguments(StampParts.Floor, Blocks.Wool)]
    [Arguments(StampParts.Wall, Blocks.Planks)]
    [Arguments(StampParts.PostAndBeam, Blocks.Log)]
    [Arguments(StampParts.Window, Blocks.GlassPane)]
    [Arguments(StampParts.Door, Blocks.OakDoor)]
    [Arguments(StampParts.WayUp, Blocks.Ladder)]
    [Arguments(StampParts.Roof, Blocks.Bricks)]
    [Arguments(StampParts.Gable, Blocks.Sandstone)]
    [Arguments(StampParts.Porch, Blocks.OakFence)]
    public async Task A_part_holds_the_blocks_its_style_names(string part, int block)
    {
        var laid = Stamped(Whole).House.Stamp.Walk(Hall).Where(owned => owned.Part.Blocks.Any(set => set.Id == block)).Select(owned => owned.Part.Name).ToList();

        await Assert.That(laid).Contains(part);
        await Assert.That(laid.Except([part, StampParts.Porch])).IsEmpty().Because("only the porch borrows the material of another part");
    }

    [Test]
    public async Task The_record_answers_a_part_of_the_house_and_the_house_whole()
    {
        var world = new VoxelWorld();
        var record = new WorldProvenance();
        Placer.Lay(world, record, Stamped(Whole).House.Stamp.As(StampParts.House), new Placement(default, new Height.Absolute(0)), Hall);

        var roof = record.BlocksOf(Hall, $"{StampParts.House}/{StampParts.Roof}");
        await Assert.That(roof).IsNotEmpty();
        await Assert.That(roof.All(column => column.Value.Courses().All(y => record.BlockAt(column.Key.X, y, column.Key.Z)?.Part == "house/roof"))).IsTrue();
        await Assert.That(record.BlocksOf(Hall, StampParts.House).Values.Sum(courses => courses.Count))
            .IsEqualTo(record.BlocksOf(Hall).Values.Sum(courses => courses.Count));
        await Assert.That(record.BlocksOf(Hall, StampParts.Roof)).IsEmpty();
        await Assert.That(record.Steps.Single().Name).IsEqualTo($"{Hall} {StampParts.House}");
    }

    [Test]
    public async Task A_word_that_only_begins_alike_is_no_part_of_the_whole()
    {
        await Assert.That(StampParts.Within("house/roof", StampParts.House)).IsTrue();
        await Assert.That(StampParts.Within("house", StampParts.House)).IsTrue();
        await Assert.That(StampParts.Within("household", StampParts.House)).IsFalse();
        await Assert.That(StampParts.Within(null, StampParts.House)).IsFalse();
    }
}
