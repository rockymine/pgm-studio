using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>The height difference of a thing to the ground: from its lowest block down to the highest block another piece owns under it.</summary>
public static class HeightDifference
{
    /// <summary>How far a stated rectangle starts over the ground, in blocks.</summary>
    public static double OverGround(StatedRect rect) => rect.Foot;

    /// <summary>How far one stated rectangle ends over another, in blocks.</summary>
    public static double OfTops(StatedRect rect, StatedRect other) => rect.Top - other.Top;

    /// <summary>How far the lowest and the highest block of a box lie over a course.</summary>
    public static (int Lowest, int Highest) OverCourse(BlockCuboid box, int course) => (box.MinY - course, box.LastY - course);

    /// <summary>For each column where a subject cut ground away over its own top, how far that ground reached over it.</summary>
    public static IReadOnlyDictionary<(int X, int Z), int> CutAway(Space space, Subject subject)
    {
        var own = subject.BlocksIn(space.Record);
        var cut = new Dictionary<(int X, int Z), int>();
        foreach (var loss in space.Taking.GetValueOrDefault(subject.Thing(), []))
            if (loss.How == Taken.Removed && loss.Piece.OfTheGround && own.TryGetValue(loss.Cell, out var courses) && loss.Courses.Highest > courses.Highest)
                cut[loss.Cell] = Math.Max(cut.GetValueOrDefault(loss.Cell), loss.Courses.Highest - courses.Highest);
        return cut;
    }

    /// <summary>The angle of the ground under the middle of a footprint, read across half its shorter side, in degrees.</summary>
    public static int Slope(IReadOnlyDictionary<(int X, int Z), int> surface, ColumnRect footprint) =>
        SurfaceGradient.Degrees(surface, footprint.Centre.X, footprint.Centre.Z, Math.Max(SurfaceGradient.Window, footprint.ShortSide / 2));

    /// <summary>Every thing's height difference to the ground under its footprint, the smallest over columns with ground below.</summary>
    public static IReadOnlyDictionary<PieceId, int> OfThings(WorldProvenance record)
    {
        var heights = new Dictionary<PieceId, int>();
        foreach (var group in record.Every.GroupBy(entry => entry.Cell))
        {
            var stack = record.StackAt(group.Key.X, group.Key.Z);
            foreach (var thing in stack.Select(held => held.Piece).Where(piece => !piece.OfTheGround).Distinct())
            {
                var lowest = stack.Where(held => held.Piece == thing).Min(held => held.Courses.Lowest);
                var ground = Highest(stack, lowest, held => held.Piece != thing);
                if (ground < 0) continue;
                var height = lowest - ground - 1;
                heights[thing] = heights.TryGetValue(thing, out var known) ? Math.Min(known, height) : height;
            }
        }
        return heights;
    }

    /// <summary>A subject's height difference to the blocks under it in each column of its footprint that has any.</summary>
    public static IReadOnlyDictionary<(int X, int Z), int> Local(WorldProvenance record, Subject subject)
    {
        var heights = new Dictionary<(int X, int Z), int>();
        var own = subject.BlocksIn(record);
        foreach (var (cell, courses) in own)
        {
            var under = Subject.Others(record, cell, own).Intersect(CourseSet.Span(0, courses.Lowest - 1));
            if (!under.IsEmpty) heights[cell] = courses.Lowest - under.Highest - 1;
        }
        return heights;
    }

    /// <summary>For each column beside a subject's footprint, how far the highest other block there lies below the subject's top.</summary>
    public static IReadOnlyDictionary<(int X, int Z), int?> Beside(WorldProvenance record, Subject subject)
    {
        var own = subject.BlocksIn(record);
        var beside = new Dictionary<(int X, int Z), int?>();
        if (own.Count == 0) return beside;
        var top = own.Values.Max(courses => courses.Highest);
        foreach (var (x, z) in own.Keys)
            foreach (var cell in new[] { (x + 1, z), (x - 1, z), (x, z + 1), (x, z - 1) })
            {
                if (own.ContainsKey(cell) || beside.ContainsKey(cell)) continue;
                var under = Subject.Others(record, cell, own).Intersect(CourseSet.Span(0, top));
                beside[cell] = under.IsEmpty ? null : top - under.Highest;
            }
        return beside;
    }

    /// <summary>How far to each side of a path the ground is read.</summary>
    public const int SideReach = 3;

    /// <summary>At each station of a line, the ground <paramref name="reach"/> blocks to its left less the ground as far right.</summary>
    public static IReadOnlyList<int?> Across(WorldProvenance record, IReadOnlyList<(int X, int Z)> line, int reach)
    {
        var across = new List<int?>(line.Count);
        for (var i = 0; i < line.Count; i++)
        {
            var (back, ahead) = (line[Math.Max(0, i - Heading)], line[Math.Min(line.Count - 1, i + Heading)]);
            var (dx, dz) = (ahead.X - back.X, ahead.Z - back.Z);
            var length = Math.Sqrt(dx * dx + dz * dz);
            if (length == 0) { across.Add(null); continue; }
            var left = Side(record, line[i], -dz / length * reach, dx / length * reach);
            var right = Side(record, line[i], dz / length * reach, -dx / length * reach);
            across.Add(left is { } high && right is { } low ? high - low : null);
        }
        return across;
    }

    /// <summary>Along a line, each station's top less the one before: the subject's own top, else the ground's.</summary>
    public static IReadOnlyList<int?> Along(WorldProvenance record, Subject subject, IReadOnlyList<(int X, int Z)> line)
    {
        var own = subject.BlocksIn(record);
        int? Top((int X, int Z) cell) => own.TryGetValue(cell, out var courses) ? courses.Highest + 1 : GroundAt(record, cell.X, cell.Z);
        var along = new List<int?>(line.Count);
        for (var i = 0; i < line.Count; i++)
            along.Add(i > 0 && Top(line[i]) is { } here && Top(line[i - 1]) is { } before ? here - before : null);
        return along;
    }

    private const int Heading = 2;

    private static int? Side(WorldProvenance record, (int X, int Z) cell, double dx, double dz) =>
        new Column(cell.X, cell.Z).Centre is var centre && Column.Holding(centre[0] + dx, centre[1] + dz) is var side
            ? GroundAt(record, side.X, side.Z) : null;

    /// <summary>The first air course over the highest ground course of a column under <paramref name="below"/>, or null.</summary>
    public static int? GroundAt(WorldProvenance record, int x, int z, int below = int.MaxValue) =>
        Highest(record.StackAt(x, z), below, held => held.Piece.OfTheGround) is >= 0 and var top ? top + 1 : null;

    private static int Highest(IReadOnlyList<ColumnPiece> stack, int below, Func<ColumnPiece, bool> counts)
    {
        var highest = -1;
        foreach (var held in stack)
            if (counts(held))
                foreach (var (floor, top) in held.Courses.Runs())
                    if (floor < below) highest = Math.Max(highest, Math.Min(top, below - 1));
        return highest;
    }

    /// <summary>Every thing whose height difference to the ground is at least <paramref name="blocks"/>.</summary>
    public static IReadOnlySet<PieceId> AtLeast(WorldProvenance record, int blocks) =>
        OfThings(record).Where(entry => entry.Value >= blocks).Select(entry => entry.Key).ToHashSet();

    /// <summary>The piece owning a column's highest course among those standing on the ground, snow aside, in <paramref name="record"/>.</summary>
    public static Func<int, int, ColumnPiece?> TopOnGround(WorldProvenance record)
    {
        var clear = AtLeast(record, 1);
        return (x, z) => record.TopAt(x, z, held => held.Piece.OfTheGround || (held.Piece.Kind != PieceKinds.Snow && !clear.Contains(held.Piece)));
    }

    /// <summary>Each column's span owned by things at least <paramref name="blocks"/> over the ground.</summary>
    public static IReadOnlyDictionary<(int X, int Z), (int Floor, int TopCourse)> Spans(WorldProvenance record, int blocks)
    {
        var clear = AtLeast(record, blocks);
        var spans = new Dictionary<(int X, int Z), (int Floor, int TopCourse)>();
        foreach (var (cell, (piece, courses, _)) in record.Every)
            if (!piece.OfTheGround && clear.Contains(piece))
                spans[cell] = spans.TryGetValue(cell, out var known)
                    ? (Math.Min(known.Floor, courses.Lowest), Math.Max(known.TopCourse, courses.Highest)) : (courses.Lowest, courses.Highest);
        return spans;
    }
}
