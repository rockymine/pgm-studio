using PgmStudio.Build.Builder;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Paint;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>The named parts of a fluid, and what a fluid and its copies make of the ground they share.</summary>
public sealed class FluidRecipeTests
{
    private const int Top = 7;
    private static readonly TerrainMaterial Sand = new SolidMaterial(Blocks.Sand);

    private static Stamp Built(FluidColumn column, params BlockPlace[] falls) => FluidRecipe.Build(new FluidSettings(
        [new FluidBody([column], [new ColumnCourse((1, 0), Top)], Sand)], Blocks.StationaryWater, (x, z) => (x, z), falls, []));

    private static IReadOnlyList<int> Courses(Stamp stamp, string part) => [.. ((StampPart)stamp.Parts.Single(at => at.Name == part)).Blocks.Select(block => block.Y)];

    [Test]
    public async Task A_dug_fluid_opens_its_ground_and_lies_on_its_bed_beside_its_bank()
    {
        var stamp = Built(new FluidColumn((0, 0), Ground: Top, Line: 6, Bed: 4), new BlockPlace(-1, 6, 0));

        await Assert.That(stamp.Parts.Select(part => part.Name)).IsEquivalentTo([StampParts.Opened, StampParts.Bed, StampParts.Fluid, StampParts.Bank, StampParts.Fall]);
        await Assert.That(Courses(stamp, StampParts.Opened)).IsEquivalentTo([5, 6, 7]);
        await Assert.That(Courses(stamp, StampParts.Bed)).IsEquivalentTo([4]);
        await Assert.That(Courses(stamp, StampParts.Fluid)).IsEquivalentTo([5, 6]);
        await Assert.That(Courses(stamp, StampParts.Bank)).IsEquivalentTo([Top]);
    }

    [Test]
    public async Task A_fluid_over_ground_it_leaves_alone_has_no_bed_and_opens_nothing()
    {
        var stamp = Built(new FluidColumn((0, 0), Ground: 4, Line: 6, Bed: null));

        await Assert.That(stamp.Parts.Select(part => part.Name)).IsEquivalentTo([StampParts.Fluid, StampParts.Bank]);
        await Assert.That(Courses(stamp, StampParts.Fluid)).IsEquivalentTo([5, 6]);
    }

    private static (VoxelWorld World, WorldProvenance Log, DressingPlacement Placed) Laid(FluidProp fluid, FoldMode symmetry, Func<int, int, KeepOut?>? kept = null)
    {
        var (world, top) = (new VoxelWorld(), new Dictionary<Column, int>());
        for (var z = -20; z < 20; z++)
            for (var x = -20; x < 20; x++)
            {
                for (var y = 0; y <= Top; y++) world.SetBlock(x, y, z, Blocks.Stone);
                top[(x, z)] = Top + 1;
            }
        var log = new WorldProvenance();
        var placed = Decorator.Decorate(world, new DressingContext(top, [fluid], kept ?? ((_, _) => null), new Fold(symmetry, 0, 0)), log);
        return (world, log, placed);
    }

    private static FluidProp Pool(int least, int most) => new()
    {
        Id = "pond", Shape = FluidShape.Pool, Outline = new() { Type = OutlineKinds.Polygon, Vertices = [[least, -6], [most, -6], [most, 6], [least, 6]] }, Radius = 1, Depth = 3, Level = Top - 2,
        Shore = 2, ShoreWander = false, Edge = 0, Seed = 5, Bank = Sand,
    };

    [Test]
    public async Task The_bank_of_one_copy_stays_off_the_ground_the_other_copy_takes()
    {
        var (world, log, _) = Laid(Pool(0, 12) with { Level = Top + 3, Depth = 2 }, FoldMode.MirrorX);

        for (var z = -6; z < 6; z++)
            for (var x = -12; x < 12; x++)
                await Assert.That(log.BlockAt(x, Top, z)?.Part).IsNotEqualTo(StampParts.Bank).Because($"({x}, {z}) lies under the water");
        for (var z = -20; z < 20; z++)
            for (var x = 0; x < 20; x++)
                for (var y = 0; y <= Top + 3; y++)
                    await Assert.That(world.GetBlock(x, y, z)).IsEqualTo(world.GetBlock(-1 - x, y, z)).Because($"({x}, {y}, {z}) and its mirror image");
    }

    [Test]
    public async Task The_bank_of_a_turned_copy_turns_its_blocks()
    {
        var (world, _, _) = Laid(Pool(8, 14) with { Points = [[8, -3], [14, -3], [14, 3], [8, 3]], Bank = new SolidMaterial(Blocks.Log, 4) }, FoldMode.Rot90);

        await Assert.That(world.GetBlock(15, Top, 0)).IsEqualTo((Blocks.Log, 4));
        await Assert.That(world.GetBlock(0, Top, 15)).IsEqualTo((Blocks.Log, 8));
    }

    [Test]
    public async Task The_bed_and_the_bank_of_the_modifier_stacks_water_are_their_own_mirror_image()
    {
        var (world, top) = (new VoxelWorld(), new Dictionary<Column, int>());
        foreach (var at in Columns.Of(new ColumnRect(-20, -14, 20, 14)))
        {
            world.SetBlock(at.X, Top, at.Z, Blocks.Stone);
            top[at] = Top + 1;
        }
        var ground = top.Keys.ToList();
        var water = Columns.Of(new ColumnRect(-15, -9, 15, 9)).ToDictionary(at => at, _ => new WetColumn(Top + 2, "river"));

        var beds = new Dictionary<string, TerrainMaterial>
        {
            ["river"] = new VoronoiMaterial(1, 5,
                [new VoronoiBand(new SolidMaterial(Blocks.Gravel), 2), new VoronoiBand(new SolidMaterial(Blocks.Sand), 1)]),
        };

        Decorator.Decorate(world, new DressingContext(top, [], (_, _) => null, new Fold(FoldMode.MirrorX, 0, 0),
            StackWater: new StackedWater(water, beds)));

        await Assert.That(ground.Except(water.Keys).Select(at => world.GetBlock(at.X, Top, at.Z)).Distinct().Count()).IsGreaterThan(2);
        await Assert.That(ground.Where(at => world.GetBlock(at.X, Top, at.Z) != world.GetBlock(-1 - at.X, Top, at.Z))).IsEmpty();
    }

    [Test]
    public async Task Ground_kept_clear_from_two_copies_is_named_in_one_complaint()
    {
        var (_, _, placed) = Laid(Pool(4, 12), FoldMode.MirrorX, (x, _) => x is 8 or -9 ? KeepOut.Approach : null);

        var held = placed.Declines.Single(finding => finding.Rule == DressingRules.HeldDry);
        await Assert.That(held.Message).Contains("dry across 24 columns");
    }
}
