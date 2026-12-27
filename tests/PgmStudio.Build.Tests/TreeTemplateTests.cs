
using PgmStudio.Geom;

namespace PgmStudio.Build.Tests.Dressing;

/// <summary>
/// The vanilla tree. What has to hold is that the three profiles are three <em>silhouettes</em> and not three
/// labels on one shape — which is exactly what parameterising the grower per species produced, and the reason
/// this builder exists at all.
/// </summary>
public sealed class TreeTemplateTests
{
    [Test]
    public async Task A_conifer_narrows_as_it_rises_and_a_blob_does_not()
    {
        var cone = Build(CanopyProfile.Cone);
        var blob = Build(CanopyProfile.Blob);

        // Measured across the crown's own courses: a cone is at its widest where it meets the trunk and ends in
        // a spire, while a blob rounds in at the bottom as well as the top.
        await Assert.That(WidthAt(cone, Lowest(cone))).IsEqualTo(Widest(cone));
        await Assert.That(WidthAt(cone, Highest(cone))).IsLessThan(WidthAt(cone, Lowest(cone)));
        await Assert.That(WidthAt(blob, Lowest(blob))).IsLessThan(Widest(blob));
        await Assert.That(WidthAt(blob, Highest(blob))).IsLessThan(Widest(blob));
    }

    [Test]
    public async Task A_conifer_is_notched_rather_than_smoothly_tapered()
    {
        // The read that says spruce is the step between layers. A radius that shrinks a little every course is
        // a party hat, so the profile steps in pairs and the silhouette has to bulge back out at least twice.
        var cone = Build(CanopyProfile.Cone);
        var widths = Courses(cone).Select(y => WidthAt(cone, y)).ToList();

        var flares = 0;
        for (var i = 1; i < widths.Count; i++) if (widths[i] > widths[i - 1]) flares++;
        await Assert.That(flares).IsGreaterThanOrEqualTo(2);
    }

    [Test]
    public async Task An_umbrella_is_wider_than_it_is_deep()
    {
        // An acacia is a flat disc on a stalk. Three courses is the whole canopy, and it reaches further out
        // than any of the rounded species.
        var umbrella = Build(CanopyProfile.Umbrella, radius: 4);

        await Assert.That(Courses(umbrella).Count).IsLessThanOrEqualTo(3);
        await Assert.That(Widest(umbrella)).IsGreaterThan(6);
    }

    [Test]
    [Arguments(CanopyProfile.Blob)]
    [Arguments(CanopyProfile.Cone)]
    [Arguments(CanopyProfile.Umbrella)]
    [Arguments(CanopyProfile.Weeping)]
    public async Task A_thinned_crown_loses_only_leaves_that_showed_to_the_air(CanopyProfile profile)
    {
        var shape = new TemplateShape(6, 4, profile);
        var full = TreeTemplate.Build(shape, 5);
        var thin = TreeTemplate.Build(shape with { Thin = 0.4 }, 5);
        var cells = new HashSet<BlockPlace>(full.Leaves.Concat(full.Trunk).Concat(full.Limbs));
        var kept = new HashSet<BlockPlace>(thin.Leaves);
        var gone = full.Leaves.Where(leaf => !kept.Contains(leaf)).ToList();

        await Assert.That(thin.Trunk).IsEquivalentTo(full.Trunk);
        await Assert.That(thin.Limbs).IsEquivalentTo(full.Limbs);
        await Assert.That(kept.IsSubsetOf(full.Leaves)).IsTrue();
        await Assert.That(gone.Count).IsGreaterThan(0);
        await Assert.That(gone.All(leaf => Faces(leaf).Any(face => !cells.Contains(face)))).IsTrue();
        await Assert.That(TreeTemplate.Build(shape with { Thin = 0.4 }, 5).Leaves).IsEquivalentTo(thin.Leaves);

        var standing = new HashSet<BlockPlace>(kept.Concat(full.Trunk).Concat(full.Limbs));
        var alone = gone.Count > 0 && kept.Any(leaf => Faces(leaf).Any(face => !cells.Contains(face))
            && !Faces(leaf).Any(standing.Contains));
        await Assert.That(alone).IsFalse();

        static IEnumerable<BlockPlace> Faces(BlockPlace at) =>
        [
            new(at.X - 1, at.Y, at.Z), new(at.X + 1, at.Y, at.Z), new(at.X, at.Y - 1, at.Z),
            new(at.X, at.Y + 1, at.Z), new(at.X, at.Y, at.Z - 1), new(at.X, at.Y, at.Z + 1),
        ];
    }

    [Test]
    public async Task A_leaning_trunk_carries_its_crown_out_over_the_lean()
    {
        // Half the read of an acacia is that the canopy is not over the roots. A crown that stayed centred on
        // the foot would make the lean look like a mistake.
        var straight = TreeTemplate.Build(new TemplateShape(6, 4, CanopyProfile.Umbrella), 5);
        var leaning = TreeTemplate.Build(new TemplateShape(6, 4, CanopyProfile.Umbrella, Lean: 4), 5);

        await Assert.That(Middle(leaning.Leaves) - Middle(straight.Leaves)).IsGreaterThan(2);
        static double Middle(IReadOnlyList<BlockPlace> cells) => cells.Average(cell => (double)cell.X);
    }

    [Test]
    public async Task A_wide_trunk_is_four_columns_and_a_plain_one_is_a_single_column()
    {
        var slim = TreeTemplate.Build(new TemplateShape(6, 3), 5);
        var wide = TreeTemplate.Build(new TemplateShape(6, 3, WideTrunk: true), 5);

        await Assert.That(Columns(slim.Trunk)).IsEqualTo(1);
        await Assert.That(Columns(wide.Trunk)).IsEqualTo(4);
        static int Columns(IReadOnlyList<BlockPlace> wood)
            => wood.Select(cell => (cell.X, cell.Z)).Distinct().Count();
    }

    [Test]
    public async Task Leaves_never_take_a_cell_the_trunk_holds_and_never_reach_the_ground()
    {
        var tree = TreeTemplate.Build(new TemplateShape(6, 3.5), 5);
        var wood = tree.Trunk.Concat(tree.Limbs).ToHashSet();

        await Assert.That(tree.Leaves.Any(cell => wood.Contains(cell))).IsFalse();
        await Assert.That(tree.Leaves.Min(cell => cell.Y)).IsGreaterThanOrEqualTo(1);
    }

    [Test]
    public async Task A_seed_always_builds_the_same_tree()
    {
        // The whole dressing stage re-exports identically because nothing in it rolls dice.
        var once = TreeTemplate.Build(new TemplateShape(6, 3.5), 9);
        var again = TreeTemplate.Build(new TemplateShape(6, 3.5), 9);
        var other = TreeTemplate.Build(new TemplateShape(6, 3.5), 10);

        await Assert.That(once.Leaves).IsEquivalentTo(again.Leaves);
        await Assert.That(once.Leaves.Count).IsNotEqualTo(other.Leaves.Count);
    }

    /// <summary>A willow's crown hangs: curtains from its rim reach well below where a rounded crown of the
    /// same reach stops, and they are strands rather than a wall, some of the rim hanging none. Four arms hold
    /// the dome up off the trunk.</summary>
    [Test]
    public async Task A_weeping_crown_hangs_curtains_from_its_rim_and_leaves_gaps_in_them()
    {
        var weeping = TreeTemplate.Build(new TemplateShape(8, 5, CanopyProfile.Weeping), 5);
        var blob = TreeTemplate.Build(new TemplateShape(8, 5, CanopyProfile.Blob), 5);

        await Assert.That(weeping.Leaves.Min(cell => cell.Y)).IsLessThan(blob.Leaves.Min(cell => cell.Y) - 2);
        await Assert.That(weeping.Leaves.Min(cell => cell.Y)).IsGreaterThanOrEqualTo(1);
        await Assert.That(weeping.Limbs.Count).IsGreaterThanOrEqualTo(4);
        await Assert.That(weeping.Leaves.Any(cell => weeping.Trunk.Concat(weeping.Limbs).Contains(cell))).IsFalse();

        // Below the dome only curtains stand: under the crown's outer ring, clear of the trunk, and not under
        // every column of that ring.
        static double Out(Column column) => Math.Sqrt(column.X * column.X + column.Z * column.Z);
        var ring = weeping.Leaves.Where(cell => cell.Y >= 7).Select(cell => (cell.X, cell.Z))
            .Where(column => Out(column) > 2).ToHashSet();
        var hanging = weeping.Leaves.Where(cell => cell.Y <= 4).Select(cell => (cell.X, cell.Z)).ToHashSet();
        await Assert.That(hanging.Count).IsGreaterThan(0);
        await Assert.That(hanging.All(ring.Contains)).IsTrue();
        await Assert.That(hanging.Count).IsLessThan(ring.Count);
    }

    private static TemplateTree Build(CanopyProfile profile, double radius = 3.4)
        => TreeTemplate.Build(new TemplateShape(6, radius, profile), 5);

    private static List<int> Courses(TemplateTree tree)
        => [.. tree.Leaves.Select(cell => cell.Y).Distinct().Order()];

    private static int WidthAt(TemplateTree tree, int y)
    {
        var row = tree.Leaves.Where(cell => cell.Y == y).ToList();
        return row.Count == 0 ? 0 : row.Max(cell => cell.X) - row.Min(cell => cell.X) + 1;
    }

    /// <summary>The widest a crown gets, in blocks — several courses may tie, so this is the width itself
    /// rather than the course it happened to be measured on.</summary>
    private static int Widest(TemplateTree tree) => Courses(tree).Max(y => WidthAt(tree, y));

    private static int Lowest(TemplateTree tree) => Courses(tree)[0];
    private static int Highest(TemplateTree tree) => Courses(tree)[^1];
}
