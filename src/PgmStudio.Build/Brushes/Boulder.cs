using PgmStudio.Criteria;
using PgmStudio.Fields.Random;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;

namespace PgmStudio.Build.Brushes;

/// <summary>One ball of a boulder.</summary>
/// <param name="Size">Blocks across.</param>
/// <param name="Lumps">How rough it is: 0 a clean ball, 1 a lumpy rock.</param>
/// <param name="Stretch">Its width, height and length as shares of its size.</param>
/// <param name="Offset">Where its centre stands from the rock's anchor.</param>
public readonly record struct BoulderPart(double Size, double Lumps = 1, Vec3? Stretch = null, Vec3 Offset = default);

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
    public static HashSet<(int X, int Y, int Z)> Body(double size, uint seed, (double X, double Z) rise) =>
        Body(new BoulderPart(size), seed, rise);

    /// <summary>The largest joined piece of one part, laid on ground rising <paramref name="rise"/> blocks per block.</summary>
    public static HashSet<(int X, int Y, int Z)> Body(BoulderPart part, uint seed, (double X, double Z) rise)
    {
        var rng = new Rng(seed);
        var turn = rng.NextDouble();
        var half = Math.Max(0.5, part.Size / 2);
        var stretch = part.Stretch ?? new Vec3(1, 1, 1);
        var ball = Icosphere.Of(Smoothness, (point, split) => point.Scaled(split == 0 ? Corner(point, rng, part.Lumps) : Middle(rng, part.Lumps)))
            .Moved(point => SlopeLie.Laid(point.Scaled(stretch).Turned(turn) * half, rise, SteepestLie) + part.Offset);
        return BlockPieces.Largest(ball.Blocks(part.Offset));
    }

    private static Vec3 Corner(Vec3 corner, Rng rng, double lumps)
    {
        double Share(double part) => part == 0 ? 0 : 1 + lumps * (rng.NextDouble() - 0.5) / 2;
        return new Vec3(Share(corner.X), Share(corner.Y), Share(corner.Z));
    }

    private static Vec3 Middle(Rng rng, double lumps)
    {
        double Share() => 1 + lumps * rng.NextDouble() / (2.0 + Smoothness * Smoothness);
        return new Vec3(Share(), Share(), Share());
    }

    /// <summary>A boulder of one part, as <see cref="Laid(IReadOnlyList{BoulderPart}, uint, ValueTuple{double, double})"/> lays it.</summary>
    public static List<(int X, int Y, int Z, bool Buried)> Laid(double size, uint seed, (double X, double Z) rise) =>
        Laid([new BoulderPart(size)], seed, rise);

    /// <summary>The parts joined into one rock that reaches down to its bed everywhere, course 0 the first over the ground.</summary>
    public static List<(int X, int Y, int Z, bool Buried)> Laid(IReadOnlyList<BoulderPart> parts, uint seed, (double X, double Z) rise)
    {
        var body = new HashSet<(int X, int Y, int Z)>();
        for (var index = 0; index < parts.Count; index++)
            body.UnionWith(Body(parts[index], unchecked(seed + (uint)index * 7919u), rise));
        var laid = new List<(int X, int Y, int Z, bool Buried)>();
        foreach (var column in body.GroupBy(block => (block.X, block.Z), block => block.Y - 1))
        {
            var (x, z) = column.Key;
            var ground = SlopeLie.Course(rise, x, z);
            var courses = column.Where(course => course >= ground).ToHashSet();
            if (courses.Count == 0) continue;
            var underside = courses.Min();
            for (var course = ground - Bed; course < underside; course++) courses.Add(course);
            laid.AddRange(courses.Select(course => (x, course, z, course < ground)));
        }
        var kept = BlockPieces.Largest(laid.Select(block => (block.X, block.Y, block.Z)));
        return [.. laid.Where(block => kept.Contains((block.X, block.Y, block.Z)))
            .OrderBy(block => block.Y).ThenBy(block => block.Z).ThenBy(block => block.X)];
    }
}
