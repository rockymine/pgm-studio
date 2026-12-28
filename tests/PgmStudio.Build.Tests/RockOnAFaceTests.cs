using PgmStudio.Build.Masks;
using PgmStudio.Build.Place;
using PgmStudio.World;
using PgmStudio.Build.Builder;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Reading;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

/// <summary>
/// The studio's placement line that keeps a boulder off steep ground: at most 60 degrees at every column it stands on,
/// read with the same gradient the paint is banded by.
/// </summary>
public sealed class RockOnAFaceTests
{
    private const string Line = "boulder off steep ground";

    /// <summary>A shelf <paramref name="shelf"/> high that drops to 8 east of <c>x</c> 31.</summary>
    private static (VoxelWorld World, Dictionary<Column, int> Top) Ledge(int shelf = 20)
    {
        var world = new VoxelWorld();
        var top = new Dictionary<Column, int>();
        for (var z = 0; z < 60; z++)
        for (var x = 0; x < 60; x++)
        {
            var height = x <= 31 ? shelf : 8;
            for (var y = 0; y < height; y++) world.SetBlock(x, y, z, Blocks.Stone);
            top[(x, z)] = height;
        }
        return (world, top);
    }

    private static PieceGround Context(
        Dictionary<Column, int> top, IReadOnlyList<PlacedPiece> pieces, IReadOnlyList<PlacementRuleJson>? lines = null)
        => new(top, pieces, Fold.None, Lines: lines);

    private static Finding? Steep(DressingPlacement placed) =>
        placed.Declined?.FirstOrDefault(finding => finding.Name == Line);

    private static BoulderPiece Crag(int x, BoulderForm form = BoulderForm.Round, int? course = null) =>
        new() { Id = "crag", X = x, Z = 30, Seed = 3, Height = course is { } y ? new Height.Absolute(y) : null, Style = new BoulderStyle { Form = form, Size = 3 } };

    [Test]
    public async Task A_boulder_with_one_column_on_a_face_is_refused_though_its_middle_lies_flat()
    {
        var (world, top) = Ledge();
        await Assert.That(SurfaceGradient.Degrees(top, 29, 30)).IsLessThan(SurfaceGradient.Level);

        var placed = PieceGround.Decorate(world, Context(top, [Crag(29)]));

        var finding = Steep(placed);
        await Assert.That(finding).IsNotNull();
        await Assert.That(finding!.Severity).IsEqualTo(Severity.Decline);
        await Assert.That(finding.Rule).IsEqualTo(DressingRules.BoulderOnAFace);
        await Assert.That(finding.Message).Contains("its slope mask does not hold at (");
        await Assert.That(placed.Boulders).IsEqualTo(0);
    }

    [Test]
    public async Task A_line_of_the_map_with_the_same_id_lets_it_stand()
    {
        var (world, top) = Ledge();

        var placed = PieceGround.Decorate(world, Context(top, [Crag(29)],
            [new PlacementRuleJson { Id = Line, For = [PieceKinds.Boulder] }]));

        await Assert.That(Steep(placed)).IsNull();
        await Assert.That(placed.Boulders).IsEqualTo(1);
    }

    [Test]
    public async Task A_line_of_the_map_with_the_same_id_states_its_own_angle_and_stays_the_studios_rule()
    {
        PlacementRuleJson[] lines = [new() { Id = Line, For = [PieceKinds.Boulder], Masks = [new MaskJson { Kind = MaskKinds.Slope, To = 80 }] }];
        var (gentle, gentleTop) = Slope(70);
        var (sheer, sheerTop) = Ledge(200);
        var (aloft, aloftTop) = Ledge(200);

        var stands = PieceGround.Decorate(gentle, Context(gentleTop, [Crag(30)], lines));
        var refused = PieceGround.Decorate(sheer, Context(sheerTop, [Crag(29)], lines));
        var stated = PieceGround.Decorate(aloft, Context(aloftTop, [Crag(29, course: 210)], lines));

        await Assert.That(stands.Boulders).IsEqualTo(1);
        await Assert.That(Steep(refused)!.Rule).IsEqualTo(DressingRules.BoulderOnAFace);
        await Assert.That(Steep(stated)).IsNull();
        await Assert.That(stated.Boulders).IsEqualTo(1);
    }

    [Test]
    public async Task A_boulder_on_a_stated_course_is_not_asked()
    {
        var (world, top) = Ledge();

        var placed = PieceGround.Decorate(world, Context(top, [Crag(29, course: 26)]));

        await Assert.That(Steep(placed)).IsNull();
    }

    /// <summary>A plane of dirt rising toward +x at <paramref name="degrees"/>.</summary>
    private static (VoxelWorld World, Dictionary<Column, int> Top) Slope(double degrees)
    {
        var world = new VoxelWorld();
        var top = new Dictionary<Column, int>();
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

    [Test]
    public async Task A_rock_of_any_form_on_ground_of_70_degrees_is_refused()
    {
        foreach (var form in Enum.GetValues<BoulderForm>())
        {
            var (world, top) = Slope(70);
            var placed = PieceGround.Decorate(world, Context(top, [Crag(30, form)]));

            await Assert.That(Steep(placed)).IsNotNull();
            await Assert.That(placed.Boulders).IsEqualTo(0);
        }
    }

    [Test]
    public async Task A_rock_on_50_degrees_stands()
    {
        var (world, top) = Slope(50);
        var placed = PieceGround.Decorate(world, Context(top, [Crag(30)]));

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
            var placed = PieceGround.Decorate(world, Context(top,
                [new BoulderPiece { Id = "slab", X = 30, Z = 30, Seed = seed, Style = new BoulderStyle { Form = form, Size = 4 } }]));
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
