using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Fluids;
using PgmStudio.Build.Builder;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Paint;
using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>The named parts of a fluid, and what a fluid and its copies make of the ground they share.</summary>
public sealed class FluidRecipeTests
{
    private const int Top = 7;

    private static Stamp Built(FluidColumn column, params BlockPlace[] falls) => FluidRecipe.Build(new FluidSettings(
        [column], Blocks.StationaryWater, falls, [])
        { Bared = [new LaidBlock(0, 4, 0, Blocks.Dirt, 0)] });

    private static IReadOnlyList<int> Courses(Stamp stamp, string part) => [.. ((StampPart)stamp.Parts.Single(at => at.Name == part)).Blocks.Select(block => block.Y)];

    [Test]
    public async Task A_dug_fluid_opens_its_ground_and_bares_what_it_lies_on()
    {
        var stamp = Built(new FluidColumn((0, 0), Ground: Top, Line: 6, Bed: 4), new BlockPlace(-1, 6, 0));

        await Assert.That(stamp.Parts.Select(part => part.Name)).IsEquivalentTo([StampParts.Opened, StampParts.Bed, StampParts.Fluid, StampParts.Fall]);
        await Assert.That(Courses(stamp, StampParts.Opened)).IsEquivalentTo([5, 6, 7]);
        await Assert.That(Courses(stamp, StampParts.Bed)).IsEquivalentTo([4]);
        await Assert.That(Courses(stamp, StampParts.Fluid)).IsEquivalentTo([5, 6]);
    }

    [Test]
    public async Task A_fluid_over_ground_it_leaves_alone_opens_nothing()
    {
        var stamp = Built(new FluidColumn((0, 0), Ground: 4, Line: 6, Bed: null));

        await Assert.That(stamp.Parts.Select(part => part.Name)).IsEquivalentTo([StampParts.Bed, StampParts.Fluid]);
        await Assert.That(Courses(stamp, StampParts.Fluid)).IsEquivalentTo([5, 6]);
    }

    private static (VoxelWorld World, WorldProvenance Log, DressingPlacement Placed) Laid(FluidPiece fluid, FoldMode symmetry, Func<int, int, bool>? kept = null)
    {
        var (world, top) = (new VoxelWorld(), new Dictionary<Column, int>());
        for (var z = -20; z < 20; z++)
            for (var x = -20; x < 20; x++)
            {
                for (var y = 0; y <= Top; y++) world.SetBlock(x, y, z, Blocks.Stone);
                top[(x, z)] = Top + 1;
            }
        var log = new WorldProvenance();
        var placed = PieceGround.Decorate(world, new PieceGround(top, [fluid], new Fold(symmetry, 0, 0), Regions: kept is null ? null : new Dictionary<string, Columns> { [PlayRegions.KeptClear] = Columns.Of(top.Keys.Where(cell => kept(cell.X, cell.Z))) }), log);
        return (world, log, placed);
    }

    private static FluidPiece Pool(int least, int most) => new()
    {
        Id = "pond", Shape = FluidShape.Pool, Outline = new() { Type = OutlineKinds.Polygon, Vertices = [[least, -6], [most, -6], [most, 6], [least, 6]] }, Shallows = 1, Depth = 3, Level = Top - 2,
        
    };

    [Test]
    public async Task Two_copies_that_lie_over_each_other_are_mirror_images()
    {
        var (world, _, _) = Laid(Pool(0, 12) with { Level = Top + 3, Depth = 2 }, FoldMode.MirrorX);

        for (var z = -20; z < 20; z++)
            for (var x = 0; x < 20; x++)
                for (var y = 0; y <= Top + 3; y++)
                    await Assert.That(world.GetBlock(x, y, z)).IsEqualTo(world.GetBlock(-1 - x, y, z)).Because($"({x}, {y}, {z}) and its mirror image");
    }

    private static readonly FluidPiece Crossing = new()
    {
        Id = "river", Outline = new() { Type = OutlineKinds.Polyline, Vertices = [[-12, -8], [10, 8]], Radius = 2.5 }, Depth = 3, Level = Top - 2,
    };

    [Test]
    public async Task A_river_that_crosses_its_own_mirror_image_is_laid_the_same_on_both_sides()
    {
        var (world, _, _) = Laid(Crossing, FoldMode.MirrorX);

        for (var z = -20; z < 20; z++)
            for (var x = 0; x < 20; x++)
                for (var y = 0; y <= Top; y++)
                    await Assert.That(world.GetBlock(x, y, z)).IsEqualTo(world.GetBlock(-1 - x, y, z)).Because($"({x}, {y}, {z}) and its mirror image");
    }

    [Test]
    public async Task A_river_that_crosses_its_own_mirror_image_cuts_no_bank_too_high()
    {
        var (world, log, _) = Laid(Crossing, FoldMode.MirrorX);

        var judged = CriteriaCatalogue.Judge(new Space(log, world), HeightCriteria.BankNotTooHigh);

        await Assert.That(judged.Where(judgement => !judgement.Met)).IsEmpty();
    }

    [Test]
    public async Task Ground_kept_clear_from_two_copies_is_named_in_one_complaint()
    {
        var (_, _, placed) = Laid(Pool(4, 12), FoldMode.MirrorX, (x, _) => x is 8 or -9);

        var held = placed.Declines.Single(finding => finding.Rule == DressingRules.HeldDry);
        await Assert.That(held.Message).Contains("dry across 24 columns");
    }
}
