using PgmStudio.Fields.Noise;
using PgmStudio.Geom;

namespace PgmStudio.Build;

/// <summary>The shape a vanilla canopy takes. Each is a radius per course rather than a code path — see
/// <see cref="CanopyProfiles"/> — which is what lets a species be a data row.</summary>
public enum CanopyProfile
{
    /// <summary>A rounded mass wrapping the top of the trunk: oak, birch, jungle, dark oak.</summary>
    Blob,
    /// <summary>Courses stepping in as they rise, in pairs, so the silhouette is notched rather than smooth —
    /// the read that says conifer.</summary>
    Cone,
    /// <summary>Three courses of a wide flat disc sitting on a leaning trunk: an acacia.</summary>
    Umbrella,
    /// <summary>A low, wide dome held up by four short arms, with curtains of leaves hanging from its rim most
    /// of the way to the ground: a willow.</summary>
    Weeping,
}

/// <summary>A vanilla tree's proportions: a trunk of a height under a shaped canopy.</summary>
/// <param name="Profile">The canopy's silhouette, which radius table cuts the crown.</param>
/// <param name="TrunkHeight">Courses of bare trunk under the canopy.</param>
/// <param name="CanopyRadius">How far the canopy reaches from the trunk at its widest.</param>
/// <param name="Lean">Blocks the trunk's top stands off its foot, an acacia's.</param>
/// <param name="WideTrunk">A 2×2 trunk, a dark oak's.</param>
/// <param name="Thin">The share of the outer leaves left out.</param>
public sealed record TemplateShape(
    double TrunkHeight = 5,
    double CanopyRadius = 3.2,
    CanopyProfile Profile = CanopyProfile.Blob,
    double Lean = 0,
    bool WideTrunk = false,
    double Thin = 0);

/// <summary>The cells of a template tree in its own frame, its foot at the origin.</summary>
/// <param name="Trunk">The stem from the foot up, a leaning one to its leaves.</param>
/// <param name="Limbs">The wood that branches or leans inside the crown.</param>
/// <param name="Leaves">The cells that are leaf.</param>
public sealed record TemplateTree(
    IReadOnlyList<BlockPlace> Trunk,
    IReadOnlyList<BlockPlace> Limbs,
    IReadOnlyList<BlockPlace> Leaves);

/// <summary>
/// Builds the vanilla tree — trunk column, canopy of a named profile.
///
/// <para>A species is a radius table rather than a code path, so the silhouettes a picker draws are the ones
/// it builds: a notched conifer and a flat acacia umbrella are rows, not knobs. A weeping crown is the one
/// profile that is more: its curtains hang from the dome rather than being a course of it.</para>
///
/// <para>Every irregularity is hash-keyed off the seed, never RNG, so a seed always builds the same tree —
/// the discipline the whole dressing stage holds so a map re-exports identically.</para>
/// </summary>
public static class TreeTemplate
{
    /// <summary>How ragged a canopy's outer surface is: the fraction of a block the edge is pushed in or out
    /// by. A canopy cut at exactly its radius is a geometric solid and reads as one.</summary>
    private const double EdgeBite = 0.9;

    /// <summary>The share of a weeping crown's rim that hangs no curtain. Every rim column hanging one is a
    /// block of leaves standing on the ground; a fifth left open is what reads as strands.</summary>
    private const double CurtainGap = 0.2;

    private static readonly Column Foot = new(0, 0);

    /// <summary>Build the tree with its foot at the origin and its trunk running up +Y.</summary>
    public static TemplateTree Build(TemplateShape shape, uint seed)
    {
        var trunkTop = Math.Max(1, (int)Math.Round(shape.TrunkHeight));
        var radius = Math.Max(1, shape.CanopyRadius);
        var trunk = Trunk(shape, trunkTop);
        var limbs = new List<BlockPlace>();
        var (fromCourse, radii) = CanopyProfiles.Of(shape.Profile, radius);

        var leaves = new List<BlockPlace>();
        var woodAt = new HashSet<BlockPlace>(trunk);
        for (var course = 0; course < radii.Count; course++)
        {
            var y = trunkTop + fromCourse + course;
            if (y < 1) continue;                              // a canopy never reaches the ground
            var courseRadius = radii[course];
            if (courseRadius <= 0) continue;

            // The canopy follows the trunk, so a leaning tree carries its crown out over the lean.
            var axis = AxisAt(shape, trunkTop, Math.Min(y, trunkTop));
            foreach (var column in axis.Within((int)Math.Ceiling(courseRadius)).Cells())
            {
                var leaf = new BlockPlace(column.X, y, column.Z);
                if (woodAt.Contains(leaf)) continue;
                if (axis.DistanceTo(column) > courseRadius + (PatternNoise.Unit(leaf.X, y, leaf.Z, seed) - 0.5) * EdgeBite) continue;
                leaves.Add(leaf);
            }
        }
        if (shape.Lean != 0)
        {
            limbs.AddRange(trunk.Where(cell => cell.Y >= trunkTop + fromCourse));
            trunk.RemoveAll(cell => cell.Y >= trunkTop + fromCourse);
        }
        if (shape.Profile == CanopyProfile.Weeping) Weep(limbs, leaves, woodAt, trunkTop, fromCourse, radii, seed);
        if (shape.Thin > 0) Thin(leaves, [.. trunk, .. limbs], shape.Thin, seed);
        return new TemplateTree(trunk, limbs, leaves);
    }

    private static void Thin(List<BlockPlace> leaves, IReadOnlyList<BlockPlace> wood, double share, uint seed)
    {
        var full = new HashSet<BlockPlace>(leaves.Concat(wood));
        var outer = leaves.Where(leaf => !BlockStep.Faces.All(face => full.Contains(face.From(leaf)))).ToHashSet();
        var gone = outer.Where(leaf => PatternNoise.Unit(leaf.X, leaf.Y, leaf.Z, seed ^ 0x7419u) < share).ToHashSet();
        full.ExceptWith(gone);
        gone.UnionWith(outer.Where(leaf => full.Contains(leaf) && !BlockStep.Faces.Any(face => full.Contains(face.From(leaf)))).ToList());
        leaves.RemoveAll(gone.Contains);
    }

    private static void Weep(List<BlockPlace> limbs, List<BlockPlace> leaves,
        HashSet<BlockPlace> woodAt, int trunkTop, int fromCourse, IReadOnlyList<double> radii, uint seed)
    {
        var widest = 0;
        for (var course = 1; course < radii.Count; course++) if (radii[course] > radii[widest]) widest = course;
        var reach = Math.Max(1, (int)Math.Round(radii[widest] * 0.4));
        foreach (var side in Sides.All)
            for (var step = 1; step <= reach; step++)
            {
                var (x, z) = Foot.Toward(side, step);
                var arm = new BlockPlace(x, trunkTop - 1 + (step - 1), z);
                if (woodAt.Add(arm)) limbs.Add(arm);
            }
        leaves.RemoveAll(woodAt.Contains);

        var rimY = trunkTop + fromCourse + widest;
        var lowest = new Dictionary<Column, int>();
        foreach (var (x, y, z) in leaves)
            lowest[(x, z)] = Math.Min(lowest.GetValueOrDefault((x, z), int.MaxValue), y);
        var hung = new HashSet<BlockPlace>(leaves);
        foreach (var (x, y, z) in leaves.ToList())
        {
            if (y != rimY || Foot.DistanceTo((x, z)) <= radii[widest] - 2) continue;
            if (PatternNoise.Unit(x, 0, z, seed ^ 0x57EEu) < CurtainGap) continue;
            var low = 1 + (int)(PatternNoise.Unit(x, 1, z, seed ^ 0x57EEu) * Math.Max(1, trunkTop - 4));
            for (var hang = lowest[(x, z)] - 1; hang >= low; hang--)
                if (!woodAt.Contains((x, hang, z)) && hung.Add((x, hang, z))) leaves.Add((x, hang, z));
        }
    }

    private static List<BlockPlace> Trunk(TemplateShape shape, int trunkTop)
    {
        var cells = new List<BlockPlace>();
        var side = shape.WideTrunk ? 2 : 1;
        var previous = AxisAt(shape, trunkTop, 0).X;
        for (var y = 0; y <= trunkTop; y++)
        {
            var axis = AxisAt(shape, trunkTop, y).X;
            for (var step = Math.Min(previous, axis); step <= Math.Max(previous, axis); step++)
                cells.AddRange(ColumnRect.FromSize(step, 0, side, side).Cells().Select(column => new BlockPlace(column.X, y, column.Z)));
            previous = axis;
        }
        return cells;
    }

    private static Column AxisAt(TemplateShape shape, int trunkTop, int y) =>
        new((int)Math.Round(shape.Lean * y / Math.Max(1, trunkTop)), 0);
}

/// <summary>The radii behind <see cref="CanopyProfile"/> — profile-as-data, the same seam
/// <c>BoulderShapes</c> uses for a rock's form. A profile is a shape, so it is a table rather than a
/// branch.</summary>
public static class CanopyProfiles
{
    /// <summary>The canopy's radius at each course, and which course above the trunk's top it starts at
    /// (negative — every canopy engulfs the last of the trunk rather than perching on it).</summary>
    public static (int FromCourse, IReadOnlyList<double> Radii) Of(CanopyProfile profile, double radius) => profile switch
    {
        CanopyProfile.Cone => (-(int)Math.Round(radius * 0.35), Cone(radius)),
        CanopyProfile.Umbrella => (0, [radius * 0.72, radius, radius * 0.72]),
        CanopyProfile.Weeping => (-1, Dome(radius)),
        _ => (-(int)Math.Round(radius * 0.5), Ellipsoid(radius)),
    };

    /// <summary>How far above the trunk's top a canopy of this profile reaches. A species subtracts it from its
    /// height to know how much of that is trunk, so a tree comes out as tall as the picker said it was — and
    /// so the two numbers cannot drift apart the way a hand-tuned pair of factors would.</summary>
    public static double Rise(CanopyProfile profile, double radius)
    {
        var (fromCourse, radii) = Of(profile, radius);
        return fromCourse + radii.Count - 1;
    }

    /// <summary>A crown's width up its own height, bottom course first, as fractions of its radius. Written
    /// out rather than evaluated from a formula because the two obvious formulas both draw something else: a
    /// sphere's slices hold full width for one course and taper away from it, which is a lens, and anything
    /// flatter holds full width everywhere, which is a cylinder — a rectangle from the side. A crown is neither.
    /// It is widest a third of the way up, carries that width for a while, and closes in faster above than
    /// below, which is what these five numbers say.</summary>
    private static readonly double[] CrownWidths = [0.72, 1.0, 1.0, 0.78, 0.42];

    /// <summary>A rounded canopy: <see cref="CrownWidths"/> stretched over as many courses as the radius
    /// warrants.</summary>
    private static IReadOnlyList<double> Ellipsoid(double radius)
    {
        var courses = Math.Max(2, (int)Math.Round(radius * 1.6));
        var radii = new double[courses + 1];
        for (var i = 0; i <= courses; i++)
        {
            var along = (double)i / courses * (CrownWidths.Length - 1);
            var step = Math.Min((int)along, CrownWidths.Length - 2);
            radii[i] = radius * (CrownWidths[step] + (CrownWidths[step + 1] - CrownWidths[step]) * (along - step));
        }
        return radii;
    }

    /// <summary>A weeping crown's dome, as fractions of its radius: wide at once and flat on top, over fewer
    /// courses than a rounded crown of the same reach, since the curtains rather than the dome carry its
    /// height.</summary>
    private static readonly double[] DomeWidths = [0.85, 1.0, 0.92, 0.6];

    private static IReadOnlyList<double> Dome(double radius)
    {
        var courses = Math.Max(3, (int)Math.Round(radius * 0.8));
        var radii = new double[courses + 1];
        for (var i = 0; i <= courses; i++)
        {
            var along = (double)i / courses * (DomeWidths.Length - 1);
            var step = Math.Min((int)along, DomeWidths.Length - 2);
            radii[i] = radius * (DomeWidths[step] + (DomeWidths[step + 1] - DomeWidths[step]) * (along - step));
        }
        return radii;
    }

    /// <summary>A conifer: courses stepping in as they rise, but <b>in pairs</b>, the lower course of each pair
    /// one wider than the upper. The notch that leaves is the whole read — a smooth linear taper is a party
    /// hat, and nobody has ever mistaken one for a spruce.</summary>
    private static IReadOnlyList<double> Cone(double radius)
    {
        var courses = (int)Math.Round(radius * 2.4);
        var radii = new double[courses + 1];
        for (var i = 0; i <= courses; i++)
        {
            var climbed = (double)i / (courses + 1);
            radii[i] = radius * (1 - climbed) * (i % 2 == 0 ? 1 : 0.62);
        }
        radii[^1] = Math.Min(radii[^1], 0.9);                 // the spire is a single block
        return radii;
    }
}
