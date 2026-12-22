using PgmStudio.Build.Builder;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Dressing;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

/// <summary>
/// DR-STEEP: a boulder standing on a face rather than on ground. The slope is read off the surface map with
/// the same gradient the paint is banded by, and the angle it is judged against is the one the theme painting
/// that cell states — handed to the pass by whoever resolved the paint, so a fixture that resolves none is not
/// asked at all.
/// </summary>
public sealed class RockOnAFaceTests
{
    /// <summary>A hillside falling one block per cell across <paramref name="fall"/> — about 45° where it
    /// falls, level on the shelf either side of it.</summary>
    private static (VoxelWorld World, Dictionary<(int X, int Z), int> Top) Hillside(int fall)
    {
        var world = new VoxelWorld();
        var top = new Dictionary<(int X, int Z), int>();
        for (var z = 0; z < 60; z++)
        for (var x = 0; x < 60; x++)
        {
            var height = 8 + Math.Clamp(fall - Math.Max(0, x - 20), 0, fall);
            for (var y = 0; y < height; y++) world.SetBlock(x, y, z, Blocks.Stone);
            top[(x, z)] = height;
        }
        return (world, top);
    }

    private static DressingContext Context(
        Dictionary<(int X, int Z), int> top, IReadOnlyList<PlacedProp> props, int? cliff)
        => new(top, props, (_, _) => null, Fold.None,
               CliffAngleAt: cliff is { } angle ? (_, _, _) => angle : null);

    private static Finding? Steep(DressingPlacement placed) =>
        placed.Declined?.FirstOrDefault(finding => finding.Rule == DressingRules.BoulderOnAFace);

    [Test]
    public async Task A_rock_on_the_face_is_named_with_the_angle_measured_and_the_angle_the_theme_calls_a_face()
    {
        var (world, top) = Hillside(fall: 30);
        // Mid-fall, where the ground drops a block a cell.
        var placed = Decorator.Decorate(world, Context(top,
            [new BoulderProp { Id = "crag", X = 30, Z = 30, Seed = 3 }], cliff: 30));

        var finding = Steep(placed);
        await Assert.That(finding).IsNotNull();
        await Assert.That(finding!.Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(finding.Message).Contains("boulder 'crag' stands at (30, 30)");
        await Assert.That(finding.Message).Contains("inclined 45 degrees, at least the 30 degrees its palette paints as a face");
        await Assert.That(finding.SubjectIds).IsEquivalentTo(new[] { "crag" });
    }

    /// <summary>A complaint, not a decline: a rock on a hillside reads badly and builds fine, so the world
    /// keeps it and the author is told where it is.</summary>
    [Test]
    public async Task The_rock_is_still_in_the_world()
    {
        var (world, top) = Hillside(fall: 30);
        var placed = Decorator.Decorate(world, Context(top,
            [new BoulderProp { Id = "crag", X = 30, Z = 30, Seed = 3 }], cliff: 30));

        await Assert.That(Steep(placed)).IsNotNull();
        await Assert.That(placed.Boulders).IsEqualTo(1);
    }

    /// <summary>The shelf at the top of the fall is level ground and holds a rock.</summary>
    [Test]
    public async Task A_rock_on_the_flat_says_nothing()
    {
        var (world, top) = Hillside(fall: 30);
        var placed = Decorator.Decorate(world, Context(top,
            [new BoulderProp { Id = "erratic", X = 8, Z = 30, Seed = 3 }], cliff: 30));

        await Assert.That(Steep(placed)).IsNull();
        await Assert.That(placed.Boulders).IsEqualTo(1);
    }

    /// <summary>The board states the angle, so the same ground is a face or is not depending on where the
    /// theme painting it cut its bands. A hillside a theme still calls meadow holds a rock.</summary>
    [Test]
    public async Task The_same_hillside_is_judged_by_the_angle_its_own_theme_states()
    {
        var (world, top) = Hillside(fall: 30);
        BoulderProp rock() => new() { Id = "crag", X = 30, Z = 30, Seed = 3 };

        await Assert.That(Steep(Decorator.Decorate(world, Context(top, [rock()], cliff: 30)))).IsNotNull();

        var (second, secondTop) = Hillside(fall: 30);
        await Assert.That(Steep(Decorator.Decorate(second, Context(secondTop, [rock()], cliff: 80)))).IsNull();
    }

    /// <summary>A caller that resolved no paint — a preview, a fixture — states no angle, and ground with no
    /// cliff stated has none to be on.</summary>
    [Test]
    public async Task A_board_whose_paint_nobody_resolved_is_not_asked()
    {
        var (world, top) = Hillside(fall: 30);
        var placed = Decorator.Decorate(world, Context(top,
            [new BoulderProp { Id = "crag", X = 30, Z = 30, Seed = 3 }], cliff: null));

        await Assert.That(Steep(placed)).IsNull();
    }

    /// <summary>The reading is the gradient the paint itself is banded by, so a rule and a band cannot
    /// disagree about how steep one cell is.</summary>
    [Test]
    public async Task The_angle_is_the_one_the_paint_is_banded_by()
    {
        var (_, top) = Hillside(fall: 30);

        await Assert.That(SurfaceGradient.Degrees(top, 30, 30)).IsGreaterThanOrEqualTo(30);
        await Assert.That(SurfaceGradient.Degrees(top, 8, 30)).IsLessThan(SurfaceGradient.Level);
    }

    /// <summary>A plane of dirt rising toward +x at <paramref name="degrees"/>.</summary>
    private static (VoxelWorld World, Dictionary<(int X, int Z), int> Top) Slope(double degrees)
    {
        var world = new VoxelWorld();
        var top = new Dictionary<(int X, int Z), int>();
        var rise = Math.Tan(degrees * Math.PI / 180);
        for (var z = 0; z < 60; z++)
        for (var x = 0; x < 60; x++)
        {
            var height = 20 + (int)Math.Round(rise * x);
            for (var y = 0; y < height; y++) world.SetBlock(x, y, z, Blocks.Dirt);
            top[(x, z)] = height;
        }
        return (world, top);
    }

    /// <summary>Ground over 45 degrees is a face whatever the palette says, and a boulder of any form stated
    /// there is declined rather than stood on it.</summary>
    [Test]
    public async Task A_rock_on_ground_steeper_than_45_degrees_is_declined()
    {
        foreach (var form in Enum.GetValues<BoulderForm>())
        {
            var (world, top) = Slope(50);
            var placed = Decorator.Decorate(world, Context(top,
                [new BoulderProp { Id = "crag", X = 30, Z = 30, Seed = 3, Style = new BoulderStyle { Form = form } }],
                cliff: null));

            var finding = Steep(placed);
            await Assert.That(finding).IsNotNull();
            await Assert.That(finding!.Severity).IsEqualTo(Severity.Decline);
            await Assert.That(finding.Message).Contains("more than the 45 degrees a boulder lies on");
            await Assert.That(placed.Boulders).IsEqualTo(0);
        }
    }

    [Test]
    public async Task A_rock_on_45_degrees_stands()
    {
        var (world, top) = Slope(45);
        var placed = Decorator.Decorate(world, Context(top,
            [new BoulderProp { Id = "crag", X = 30, Z = 30, Seed = 3, Style = new BoulderStyle { Form = BoulderForm.Round } }],
            cliff: null));

        await Assert.That(Steep(placed)).IsNull();
        await Assert.That(placed.Boulders).IsEqualTo(1);
    }

    /// <summary>A rock of every form laid on a 30 degree slope rests on it: every column it stands in reaches down
    /// to the ground's top block, none floats over it and none is sunk under it.</summary>
    [Test]
    public async Task A_rock_on_a_30_degree_slope_rests_on_the_ground_in_every_column()
    {
        foreach (var form in Enum.GetValues<BoulderForm>())
        foreach (var seed in new uint[] { 3, 4, 5 })
        {
            var (world, top) = Slope(30);
            var placed = Decorator.Decorate(world, Context(top,
                [new BoulderProp { Id = "slab", X = 30, Z = 30, Seed = seed, Style = new BoulderStyle { Form = form, Size = 4 } }],
                cliff: null));
            await Assert.That(placed.Boulders).IsEqualTo(1);

            var columns = 0;
            for (var z = 15; z < 45; z++)
            for (var x = 15; x < 45; x++)
            {
                var lowest = Enumerable.Range(1, 120).FirstOrDefault(y => world.GetBlock(x, y, z).Id is not (Blocks.Dirt or Blocks.Air));
                if (lowest == 0) continue;
                columns++;
                await Assert.That(lowest).IsBetween(top[(x, z)] - 2, top[(x, z)]);
            }
            await Assert.That(columns).IsGreaterThan(20);
        }
    }
}
