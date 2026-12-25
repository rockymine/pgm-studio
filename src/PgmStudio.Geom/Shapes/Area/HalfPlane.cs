namespace PgmStudio.Geom;

/// <summary>A PGM <c>half</c> region seen from above: every point on the side its normal points to, the plane included.</summary>
/// <param name="OriginX">The x of a point on the plane.</param>
/// <param name="OriginZ">The z of a point on the plane.</param>
/// <param name="NormalX">The normal's x.</param>
/// <param name="NormalZ">The normal's z.</param>
public readonly record struct HalfPlane(double OriginX, double OriginZ, double NormalX, double NormalZ)
{
    /// <summary>The plane whose line lies equally far from two points, its normal from the first to the second.</summary>
    public static HalfPlane Between((double X, double Z) first, (double X, double Z) second) =>
        new((first.X + second.X) / 2, (first.Z + second.Z) / 2, second.X - first.X, second.Z - first.Z);

    /// <summary>This plane turned onto the board axis its normal lies nearer; null on a diagonal.</summary>
    public HalfPlane? OnAxis() => Math.Abs(NormalX) == Math.Abs(NormalZ) ? null
        : Math.Abs(NormalX) > Math.Abs(NormalZ) ? this with { NormalZ = 0 } : this with { NormalX = 0 };

    /// <summary>How many blocks a point lies from the plane's line.</summary>
    public double Away(double x, double z)
    {
        var (footX, footZ) = Foot(x, z);
        return new Vec3(footX - x, 0, footZ - z).Length;
    }

    /// <summary>The point on the plane's line nearest to a point.</summary>
    public (double X, double Z) Foot(double x, double z)
    {
        var (imageX, imageZ) = Image(x, z);
        return ((x + imageX) / 2, (z + imageZ) / 2);
    }

    /// <summary>Whether PGM holds the point, by its own arithmetic: unit normal, then <c>n · p ≥ n · origin</c>.</summary>
    public bool Contains(double x, double z)
    {
        var (unitX, unitZ, offset) = Plane;
        return unitX * x + unitZ * z >= offset;
    }

    /// <summary>The mirror image of a point across the plane, rounded as PGM rounds it; a zero normal leaves it.</summary>
    public (double X, double Z) Image(double x, double z)
    {
        if (NormalX == 0 && NormalZ == 0) return (x, z);
        var (unitX, unitZ, offset) = Plane;
        var twice = 2 * (x * unitX + z * unitZ - offset);
        return (x - unitX * twice, z - unitZ * twice);
    }

    // PGM HalfspaceRegion and MirroredRegion: the normal is normalized once and the offset is its dot with the origin.
    private (double UnitX, double UnitZ, double Offset) Plane
    {
        get
        {
            var length = Math.Sqrt(NormalX * NormalX + NormalZ * NormalZ);
            double unitX = NormalX / length, unitZ = NormalZ / length;
            return (unitX, unitZ, unitX * OriginX + unitZ * OriginZ);
        }
    }

    /// <summary>Whether PGM holds the block column, tested at its centre.</summary>
    public bool Contains(Column column) => Contains(column.X + 0.5, column.Z + 0.5);
}

/// <summary>A convex area as PGM states one: a rectangle intersected with half planes for its slanted edges.</summary>
/// <param name="Bounds">The rectangle round the piece, on whole blocks.</param>
/// <param name="Halves">One half plane per slanted edge.</param>
public sealed record ConvexPiece(Rectangle Bounds, IReadOnlyList<HalfPlane> Halves)
{
    /// <summary>Whether PGM holds the block column, tested at its centre.</summary>
    public bool Contains(Column column) =>
        RegionSpan.Contains(Bounds, column) && Halves.All(half => half.Contains(column));
}

/// <summary>
/// A polygon on block corners cut into convex pieces PGM can state, holding exactly the blocks
/// <see cref="Polygon.CentresInside"/> gives the same ring.
/// </summary>
public static class HalfPlanes
{
    /// <summary>The distance, in steps of a block centre along a normal, every plane keeps from the nearest centre.</summary>
    public const double Margin = 0.25;

    /// <summary>The convex pieces whose union holds the ring's blocks; empty for a ring with no area.</summary>
    /// <param name="corners">A simple ring on block corners, either winding.</param>
    public static IReadOnlyList<ConvexPiece> Cover(IReadOnlyList<(int X, int Z)> corners)
    {
        var ring = new List<(int X, int Z)>();
        foreach (var corner in corners)
            if (ring.Count == 0 || ring[^1] != corner) ring.Add(corner);
        Straighten(ring);
        if (ring.Count < 3) return [];

        var points = ring.Select(corner => new double[] { corner.X, corner.Z }).ToList();
        var pieces = Triangulation.EarClip(points).Select(triangle => new List<int> { triangle.A, triangle.B, triangle.C }).ToList();
        Merge(pieces, ring);

        var outer = new HashSet<(int From, int To)>();
        for (var i = 0; i < ring.Count; i++) outer.Add((i, (i + 1) % ring.Count));

        return [.. pieces.Select(piece => Piece(piece, ring, outer))];
    }

    private static ConvexPiece Piece(List<int> piece, List<(int X, int Z)> ring, HashSet<(int From, int To)> outer)
    {
        var halves = new List<HalfPlane>();
        for (var i = 0; i < piece.Count; i++)
        {
            int from = piece[i], to = piece[(i + 1) % piece.Count];
            var (startX, startZ) = ring[from];
            var (endX, endZ) = ring[to];
            int edgeX = endX - startX, edgeZ = endZ - startZ;
            if (edgeX == 0 || edgeZ == 0) continue;

            var divisor = Gcd(Math.Abs(edgeX), Math.Abs(edgeZ));
            int normalX = -edgeZ / divisor, normalZ = edgeX / divisor;
            var included = !outer.Contains((from, to)) || normalX > 0;
            var shift = included ? -Margin : Margin;
            halves.Add(Math.Abs(normalZ) == 1 && Math.Abs(normalX) != 1
                ? new HalfPlane(startX, startZ + shift / normalZ, normalX, normalZ)
                : new HalfPlane(startX + shift / normalX, startZ, normalX, normalZ));
        }

        var bounds = new Rectangle(
            piece.Min(i => ring[i].X), piece.Min(i => ring[i].Z), piece.Max(i => ring[i].X), piece.Max(i => ring[i].Z));
        return new ConvexPiece(bounds, halves);
    }

    private static void Straighten(List<(int X, int Z)> ring)
    {
        if (ring.Count > 1 && ring[0] == ring[^1]) ring.RemoveAt(ring.Count - 1);

        var removed = true;
        while (removed && ring.Count >= 3)
        {
            removed = false;
            for (var i = 0; i < ring.Count; i++)
            {
                var previous = ring[(i + ring.Count - 1) % ring.Count];
                var next = ring[(i + 1) % ring.Count];
                if (Cross(previous, ring[i], next) != 0) continue;
                ring.RemoveAt(i);
                removed = true;
                break;
            }
        }

        if (ring.Count >= 3 && TwiceArea(ring) < 0) ring.Reverse();
    }

    private static void Merge(List<List<int>> pieces, List<(int X, int Z)> ring)
    {
        var merged = true;
        while (merged)
        {
            merged = false;
            for (var first = 0; first < pieces.Count && !merged; first++)
                for (var second = first + 1; second < pieces.Count && !merged; second++)
                    if (Joined(pieces[first], pieces[second], ring) is { } joined)
                    {
                        pieces[first] = joined;
                        pieces.RemoveAt(second);
                        merged = true;
                    }
        }
    }

    private static List<int>? Joined(List<int> first, List<int> second, List<(int X, int Z)> ring)
    {
        for (var i = 0; i < first.Count; i++)
        {
            int start = first[i], end = first[(i + 1) % first.Count];
            var j = second.IndexOf(end);
            if (j < 0 || second[(j + 1) % second.Count] != start) continue;

            var joined = new List<int>();
            for (var k = 0; k < first.Count; k++) joined.Add(first[(i + 1 + k) % first.Count]);
            for (var k = 2; k < second.Count; k++) joined.Add(second[(j + k) % second.Count]);
            return Convex(joined, ring) ? Straightened(joined, ring) : null;
        }
        return null;
    }

    private static bool Convex(List<int> piece, List<(int X, int Z)> ring)
    {
        for (var i = 0; i < piece.Count; i++)
            if (Cross(ring[piece[(i + piece.Count - 1) % piece.Count]], ring[piece[i]], ring[piece[(i + 1) % piece.Count]]) < 0)
                return false;
        return true;
    }

    private static List<int> Straightened(List<int> piece, List<(int X, int Z)> ring) =>
        [.. piece.Where((corner, i) =>
            Cross(ring[piece[(i + piece.Count - 1) % piece.Count]], ring[corner], ring[piece[(i + 1) % piece.Count]]) != 0)];

    private static long Cross((int X, int Z) previous, (int X, int Z) corner, (int X, int Z) next) =>
        (long)(corner.X - previous.X) * (next.Z - corner.Z) - (long)(corner.Z - previous.Z) * (next.X - corner.X);

    private static long TwiceArea(List<(int X, int Z)> ring)
    {
        long sum = 0;
        for (var i = 0; i < ring.Count; i++)
        {
            var (x, z) = ring[i];
            var (nextX, nextZ) = ring[(i + 1) % ring.Count];
            sum += (long)x * nextZ - (long)nextX * z;
        }
        return sum;
    }

    private static int Gcd(int first, int second) => second == 0 ? first : Gcd(second, first % second);
}
