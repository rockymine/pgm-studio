using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Stated;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Build.Tests.Recipes;

/// <summary>The library recipe of a standard piece covers the columns the piece takes.</summary>
public sealed class StandardPieceLibraryTests
{
    [Test]
    [Arguments(3, 3)]
    [Arguments(3, 4)]
    [Arguments(4, 3)]
    [Arguments(4, 4)]
    public async Task A_marker_fills_its_columns_over_three_courses(int width, int depth)
    {
        var cells = Cells(StandardForms.Laid(StandardForms.Marker(width, depth)));

        await Assert.That(cells).IsEquivalentTo(ObjectiveFootprint.Centred(0, 0, width, depth).Box(0, MarkerSeat.Size - 1).Blocks().ToList());
    }

    [Test]
    [Arguments(SpawnPad.Narrow)]
    [Arguments(SpawnPad.Straddling)]
    [Arguments(SpawnPad.Centred)]
    public async Task A_pad_fills_its_square(int size)
    {
        var cells = Cells(StandardForms.Laid(StandardForms.Pad(size)));

        await Assert.That(cells).IsEquivalentTo(ObjectiveFootprint.Centred(0, 0, size, size).Box(0, 0).Blocks().ToList());
    }

    [Test]
    public async Task A_stated_material_takes_every_block_and_a_colour_only_the_wool()
    {
        var stone = new BlockState(Blocks.Stone, 0);
        var red = new BlockState(Blocks.Wool, 14);

        await Assert.That(Blocksof(StandardForms.Laid(StandardForms.Pad(3), material: stone)).All(block => block.Id == Blocks.Stone)).IsTrue();
        await Assert.That(Blocksof(StandardForms.Laid(StandardForms.Pad(3), red)).All(block => block.Data == 14)).IsTrue();
        await Assert.That(Blocksof(StandardForms.Laid("observer", red)).All(block => block.Id == Blocks.Bedrock)).IsTrue();
    }

    private static IEnumerable<PgmStudio.World.LaidBlock> Blocksof(Stamp stamp) => stamp.Parts.OfType<StampPart>().SelectMany(part => part.Blocks);

    private static List<BlockPlace> Cells(Stamp stamp) => [.. Blocksof(stamp).Select(block => new BlockPlace(block.X, block.Y, block.Z))];
}
