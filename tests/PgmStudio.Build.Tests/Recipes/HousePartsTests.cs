using PgmStudio.Build.Place;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Lay;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>A stamped house names the part each of its blocks belongs to, and the record keeps the names under the house's own.</summary>
public sealed class HousePartsTests
{
    private const int FloorY = 64;

    private static readonly PieceId Hall = new(PieceKinds.House, "hall", 0);

    private static readonly HouseStyle Whole = new()
    {
        Foundation = new Foundation { Depth = 1, Footing = true },
        Storeys =
        [
            new Storey { Clear = 3, Bays = 4, Head = true, Windows = WindowStyle.Glazed, Border = 1, Inlay = 4 },
            new Storey { Clear = 3, Head = true, Windows = WindowStyle.Glazed },
        ],
        Beams = 1,
        Doorway = new Doorway { Door = DoorMaterial.OakDoor },
        Porch = new PorchStyle { Depth = 3, Edge = Side.North },
        Roof = new RoofStyle { Form = RoofForm.Gable, GableWindows = new WindowStyle { Form = WindowForm.Pane, Width = 1, Height = 1, Sill = 1 } },
    };

    private static (VoxelWorld World, Stamp House) Stamped(HouseStyle style, params PaintRuleJson[] paint)
    {
        var world = new VoxelWorld();
        return (world, LaidHouse.Into(world, new BuildingPlan(ColumnRect.FromSize(0, 0, 13, 13)), FloorY, style, paint: paint));
    }

    [Test]
    public async Task Each_block_stands_under_one_part_and_no_block_is_left_out()
    {
        var (world, house) = Stamped(Whole);
        var blocks = house.Walk(Hall).SelectMany(owned => owned.Part.Blocks).ToList();

        await Assert.That(blocks.Select(block => (block.X, block.Y, block.Z)).Distinct().Count()).IsEqualTo(blocks.Count);
        await Assert.That(blocks.All(block => world.GetBlock(block.X, block.Y, block.Z).Id == Blocks.Air == (block.Id == Blocks.Air))).IsTrue();
        var standing = world.Chunks.Keys.SelectMany(chunk => ColumnRect.FromSize(chunk.Cx * 16, chunk.Cz * 16, 16, 16).Cells())
            .Sum(cell => Enumerable.Range(0, VoxelWorld.MaxHeight).Count(y => world.GetBlock(cell.X, y, cell.Z).Id != Blocks.Air));
        await Assert.That(blocks.Count(block => block.Id != Blocks.Air)).IsEqualTo(standing);
    }

    [Test]
    [Arguments(StampParts.Foundation)]
    [Arguments(StampParts.Floor)]
    [Arguments(StampParts.Wall)]
    [Arguments(StampParts.Footing)]
    [Arguments(StampParts.Border)]
    [Arguments(StampParts.Inlay)]
    [Arguments(StampParts.Head)]
    [Arguments(StampParts.Post)]
    [Arguments(StampParts.Bay)]
    [Arguments(StampParts.Beam)]
    [Arguments(StampParts.Roof)]
    [Arguments(StampParts.Verge)]
    [Arguments(StampParts.Gable)]
    [Arguments(StampParts.Canopy)]
    [Arguments(StampParts.CanopyVerge)]
    [Arguments(StampParts.PorchPost)]
    public async Task A_rule_on_a_part_paints_every_block_of_it_and_no_other(string part)
    {
        var (world, house) = Stamped(Whole, LaidHouse.Paint(new SolidMaterial(Blocks.Wool), part));
        var painted = house.Walk(Hall).SelectMany(owned => owned.Part.Blocks, (owned, block) => (owned.Part.Name, Wool: world.GetBlock(block.X, block.Y, block.Z).Id == Blocks.Wool)).ToList();

        await Assert.That(painted.Any(block => block.Name == part)).IsTrue();
        await Assert.That(painted.Where(block => block.Wool != (block.Name == part))).IsEmpty();
    }

    [Test]
    [Arguments(StampParts.Window)]
    [Arguments(StampParts.GableWindow)]
    [Arguments(StampParts.Door)]
    [Arguments(StampParts.WayUp)]
    [Arguments(StampParts.Rail)]
    public async Task The_house_has_the_part(string part) =>
        await Assert.That(Stamped(Whole).House.Walk(Hall).Where(owned => owned.Part.Name == part).SelectMany(owned => owned.Part.Blocks)).IsNotEmpty();

    [Test]
    public async Task The_record_answers_a_part_of_the_house_and_the_house_whole()
    {
        var world = new VoxelWorld();
        var record = new WorldProvenance();
        Placer.Lay(world, record, Stamped(Whole).House.As(StampParts.House), new Placement(default, new Height.Absolute(0)), Hall);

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
