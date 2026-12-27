using PgmStudio.Criteria;
using PgmStudio.Fields.Random;
using PgmStudio.Geom;

namespace PgmStudio.Build.Brushes;

/// <summary>One ball of a boulder.</summary>
/// <param name="Size">Blocks across.</param>
/// <param name="Share">How far its corners move, as a share of its size.</param>
/// <param name="Stretch">Its width, height and length as shares of its size.</param>
/// <param name="Offset">Where its centre stands from the rock's anchor.</param>
public readonly record struct BoulderPart(double Size, double Share = 0.25, Vec3? Stretch = null, Vec3 Offset = default);

/// <summary>The boulder brush: a ball roughened by a seed, turned, laid at the ground's angle and filled.</summary>
public static class Boulder
{
    /// <summary>How many times each triangle of the ball is split.</summary>
    public const int Smoothness = 2;

    /// <summary>The steepest ground a body is laid on, in degrees.</summary>
    public const int SteepestLie = SlopeCriteria.BoulderMost;

    /// <summary>How many courses of a laid boulder stand under the ground.</summary>
    public const int Bed = 1;

    /// <summary>The blocks of one boulder <paramref name="size"/> blocks across, about the origin.</summary>
    public static HashSet<BlockPlace> Body(double size, uint seed, (double X, double Z) rise) =>
        Body(new BoulderPart(size), seed, rise);

    /// <summary>The largest joined piece of one part, laid on ground rising <paramref name="rise"/> blocks per block.</summary>
    public static HashSet<BlockPlace> Body(BoulderPart part, uint seed, (double X, double Z) rise)
    {
        var rng = new Rng(seed);
        var turn = rng.NextDouble();
        var half = Math.Max(0.5, part.Size / 2);
        var stretch = part.Stretch ?? new Vec3(1, 1, 1);
        var ball = Icosphere.Of(Smoothness, (point, split) => point.Scaled(split == 0 ? Corner(point, rng, part.Share) : Middle(rng, part.Share)))
            .Moved(point => BodyOnSlope.Laid(point.Scaled(stretch).Turned(turn) * half, rise, SteepestLie) + part.Offset);
        return BlockMass.Largest(ball.Blocks(part.Offset));
    }

    private static Vec3 Corner(Vec3 corner, Rng rng, double share)
    {
        double Moved(double part) => part == 0 ? 0 : 1 + 4 * share * (rng.NextDouble() - 0.5) / 2;
        return new Vec3(Moved(corner.X), Moved(corner.Y), Moved(corner.Z));
    }

    private static Vec3 Middle(Rng rng, double share)
    {
        double Moved() => 1 + 4 * share * rng.NextDouble() / (2.0 + Smoothness * Smoothness);
        return new Vec3(Moved(), Moved(), Moved());
    }

    /// <summary>A boulder of one part, as <see cref="Laid(IReadOnlyList{BoulderPart}, uint, ValueTuple{double, double})"/> lays it.</summary>
    public static List<(int X, int Y, int Z, bool Buried)> Laid(double size, uint seed, (double X, double Z) rise) =>
        Laid([new BoulderPart(size)], seed, rise);

    /// <summary>The parts joined into one rock that reaches down to its bed everywhere, course 0 the first over the ground.</summary>
    public static List<(int X, int Y, int Z, bool Buried)> Laid(IReadOnlyList<BoulderPart> parts, uint seed, (double X, double Z) rise)
    {
        var body = new HashSet<BlockPlace>();
        for (var index = 0; index < parts.Count; index++)
            body.UnionWith(Body(parts[index], unchecked(seed + (uint)index * 7919u), rise));
        var laid = new List<(int X, int Y, int Z, bool Buried)>();
        foreach (var column in body.GroupBy(block => (block.X, block.Z), block => block.Y - 1))
        {
            var (x, z) = column.Key;
            var ground = BodyOnSlope.Course(rise, x, z);
            var courses = column.Where(course => course >= ground).ToHashSet();
            if (courses.Count == 0) continue;
            var underside = courses.Min();
            for (var course = ground - Bed; course < underside; course++) courses.Add(course);
            laid.AddRange(courses.Select(course => (x, course, z, course < ground)));
        }
        var kept = WithoutSingles(BlockMass.Largest(laid.Select(block => new BlockPlace(block.X, block.Y, block.Z))));
        return [.. laid.Where(block => kept.Contains((block.X, block.Y, block.Z)))
            .OrderBy(block => block.Y).ThenBy(block => block.Z).ThenBy(block => block.X)];
    }

    /// <summary>The rock without the blocks that touch it at one side only.</summary>
    private static HashSet<BlockPlace> WithoutSingles(IEnumerable<BlockPlace> rock)
    {
        var kept = rock.ToHashSet();
        while (kept.RemoveWhere(block => BlockStep.Faces.Count(step => kept.Contains(step.From(block))) == 1) > 0) { }
        return kept;
    }
}
