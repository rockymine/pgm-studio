using PgmStudio.Build.Masks;
using PgmStudio.Build.Paint;
using PgmStudio.Fields.Noise;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Build.Tests;

/// <summary>
/// Which blocks one paint rule lays: its top courses, where every mask holds, and nothing on covered ground.
/// </summary>
public sealed class PaintRuleTests
{
    private const int Rock = 4, Sand = 12;

    /// <summary>The columns the rule lays on ground standing at the tops given, each four courses deep.</summary>
    private static List<BlockPlace> Laid(IReadOnlyDictionary<Column, int> tops, PaintRule rule, Func<Column, bool>? open = null, Func<int, int, Column>? sampleOf = null)
    {
        var ground = tops.ToDictionary(column => column.Key,
            column => new RuledColumn(column.Value, open?.Invoke(column.Key) ?? true, CourseSet.Span(Math.Max(1, column.Value - 3), column.Value)));
        return [.. new RuledGround(ground, new MaskSurroundings(new VoxelWorld(), sampleOf ?? ((x, z) => (x, z))), [default])
            .Laid(rule).SelectMany(image => image).Select(block => new BlockPlace(block.X, block.Y, block.Z))];
    }

    private static Dictionary<Column, int> Ground(int width, Func<int, int> topAt) =>
        ColumnRect.FromSize(0, 0, width, 9).Cells().ToDictionary(cell => cell, cell => topAt(cell.X));

    private static PaintRule Rule(params Mask[] masks) => new(new SolidMaterial(Sand), masks);

    [Test]
    public async Task A_rule_lays_as_many_top_courses_as_it_states()
    {
        var laid = Laid(new Dictionary<Column, int> { [(0, 0)] = 20 }, Rule(new DepthMask(To: 2)));

        await Assert.That(laid).IsEquivalentTo([new BlockPlace(0, 20, 0), new BlockPlace(0, 19, 0)]);
    }

    [Test]
    public async Task Every_mask_of_a_rule_must_hold()
    {
        var terraces = Ground(30, x => x < 15 ? 10 : 20);
        var rule = Rule(new DepthMask(To: 1), new HeightMask(15, 25), new SlopeMask(To: 30), new CellsMask(new HashSet<Column> { (2, 4), (16, 4), (25, 4) }));

        await Assert.That(Laid(terraces, rule)).IsEquivalentTo([new BlockPlace(25, 20, 4)])
            .Because("x 2 stands too low and x 16 lies on the face");
    }

    [Test]
    public async Task A_steep_rule_lays_on_the_side_of_a_hill_and_not_on_its_flat_top()
    {
        var hill = Ground(30, x => x < 10 ? 10 : x < 20 ? 10 + 2 * (x - 9) : 30);

        var laid = Laid(hill, Rule(new DepthMask(To: 1), new SlopeMask(From: 41))).Select(block => block.X).ToHashSet();

        await Assert.That(laid).Contains(15);
        await Assert.That(laid.Any(x => x is < 7 or > 22)).IsFalse();
    }

    [Test]
    public async Task A_patch_under_the_floor_of_its_rule_stays_unpainted_and_its_holes_stay_holes()
    {
        var plain = ColumnRect.FromSize(0, 0, 20, 9).Cells().ToDictionary(cell => cell, _ => 20);
        var cells = ColumnRect.FromSize(1, 1, 4, 4).Cells().Where(cell => cell != (2, 2)).Append((10, 5)).Append((11, 6)).ToHashSet();
        var rule = Rule(new DepthMask(To: 2), new CellsMask(cells));

        await Assert.That(Laid(plain, rule).Count).IsEqualTo(34);
        var laid = Laid(plain, rule with { PatchFloor = 15 });
        await Assert.That(laid.Count).IsEqualTo(30);
        await Assert.That(laid.All(block => block.X < 5 && (block.X, block.Z) != (2, 2))).IsTrue();
        await Assert.That(Laid(plain, rule with { PatchFloor = 16 })).IsEmpty();
    }

    private static Dictionary<BlockPlace, int> Painted(TerrainMaterial material, params Mask[] masks)
    {
        var ground = ColumnRect.FromSize(0, 0, 9, 9).Cells().ToDictionary(cell => cell, _ => new RuledColumn(10, true, CourseSet.Span(7, 10)));
        return new RuledGround(ground, new MaskSurroundings(new VoxelWorld(), (x, z) => (x, z)), [default])
            .Laid(new PaintRule(material, masks)).SelectMany(image => image).ToDictionary(block => new BlockPlace(block.X, block.Y, block.Z), block => block.Id);
    }

    [Test]
    public async Task A_band_read_inwards_counts_its_rings_from_the_edge_of_the_ground()
    {
        var rings = new BandedMaterial(new BandStack([new(new SolidMaterial(Rock), 2), new(new SolidMaterial(Sand), 1)], BandEnding.Hold), BandAxis.Inward);

        var laid = Painted(rings, new DepthMask(To: 1));

        await Assert.That(laid.Where(block => block.Value == Rock).Select(block => block.Key.X).Order().Distinct()).IsEquivalentTo(Enumerable.Range(0, 9));
        await Assert.That(laid.Where(block => block.Value == Sand).Select(block => (Column)(block.Key.X, block.Key.Z)))
            .IsEquivalentTo(ColumnRect.FromSize(2, 2, 5, 5).Cells());
    }

    [Test]
    public async Task Stripes_along_a_wall_run_round_the_edge_of_the_ground()
    {
        var stripes = new WallRunMaterial([new(new SolidMaterial(Rock), 2), new(new SolidMaterial(Sand), 2)]);

        var laid = Painted(stripes, new DepthMask(To: 1)).Where(block => block.Key.Z == 0).OrderBy(block => block.Key.X).Select(block => block.Value).ToList();

        await Assert.That(laid.Zip(laid.Skip(1)).Count(pair => pair.First != pair.Second)).IsGreaterThanOrEqualTo(3);
    }

    [Test]
    public async Task A_frame_closes_at_the_lowest_course_a_rule_keeps()
    {
        var frame = new WallFrameMaterial(new SolidMaterial(Rock), new SolidMaterial(Sand), Angle: 360);

        var laid = Painted(frame, new DepthMask(To: 3));

        await Assert.That(new[] { 10, 9, 8 }.Select(y => laid[new BlockPlace(4, y, 4)])).IsEquivalentTo([Rock, Sand, Rock]);
    }

    [Test]
    public async Task Covered_ground_takes_no_rule()
    {
        await Assert.That(Laid(Ground(3, _ => 10), Rule(new DepthMask(To: 1)), open: cell => cell.X == 1).All(block => block.X == 1)).IsTrue();
    }

    [Test]
    public async Task Noise_lays_patches_and_reads_the_same_at_the_same_sample()
    {
        var plain = ColumnRect.FromSize(0, 0, 40, 40).Cells().ToDictionary(cell => cell, _ => 20);

        var laid = Laid(plain, Rule(new DepthMask(To: 1), new FieldMask(new NoiseField(3, 6, 2, PatternNoise.NoiseShape.Plain).At, From: 0.5)), sampleOf: (x, z) => (Math.Min(x, 39 - x), z))
            .Select(block => new Column(block.X, block.Z)).ToHashSet();

        await Assert.That(laid.Count).IsGreaterThan(200).And.IsLessThan(1400).Because("about half the ground, in patches");
        await Assert.That(laid.All(cell => laid.Contains((39 - cell.X, cell.Z)))).IsTrue();
    }

    [Test]
    public async Task What_is_left_of_a_rule_is_what_no_later_one_lies_over()
    {
        var (whole, half) = (Columns.Of(ColumnRect.FromSize(0, 0, 4, 1)), Columns.Of(ColumnRect.FromSize(2, 0, 2, 1)));

        var claims = PaintRuleClaims.Of([("under", half), ("wide", whole), ("", half), ("wet", null)]);

        await Assert.That(claims.Select(claim => (claim.Rule, claim.Columns, claim.Shadowed, claim.Judged))).IsEquivalentTo(
            new[] { ("under", 0, 2, true), ("wide", 2, 2, true), ("wet", 0, 0, false) }, TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(claims[1].Runs).IsEquivalentTo([0, 0, 1]);
    }
}
