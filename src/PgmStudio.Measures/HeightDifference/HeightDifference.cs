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
    public static IReadOnlyDictionary<Column, int> CutAway(Space space, Subject subject)
    {
        var own = subject.BlocksIn(space.Record);
        var cut = new Dictionary<Column, int>();
        foreach (var loss in space.Taking.GetValueOrDefault(subject.Thing(), []))
            if (loss.How == Taken.Removed && loss.Piece.OfTheGround && own.TryGetValue(loss.Cell, out var courses) && loss.Courses.Highest > courses.Highest)
                cut[loss.Cell] = Math.Max(cut.GetValueOrDefault(loss.Cell), loss.Courses.Highest - courses.Highest);
        return cut;
    }

    /// <summary>The angle of the ground under the middle of a footprint, read across half its shorter side, in degrees.</summary>
    public static int Slope(IReadOnlyDictionary<Column, int> surface, ColumnRect footprint) =>
        SurfaceGradient.Degrees(surface, footprint.Centre.X, footprint.Centre.Z, Math.Max(SurfaceGradient.Window, footprint.ShortSide / 2));

    /// <summary>Every thing's height difference to the ground under its footprint, the smallest over columns with ground below.</summary>
    public static IReadOnlyDictionary<PieceId, int> OfThings(WorldProvenance record)
    {
        var heights = new Dictionary<PieceId, int>();
        foreach (var group in record.Every.GroupBy(entry => entry.Cell))
        {
            var (x, z) = group.Key;
            foreach (var thing in group.Select(entry => entry.Held.Piece).Where(piece => !piece.OfTheGround).Distinct())
                if (OverOthers(Extent.Held(record, x, z, held => held.Piece == thing), Extent.Held(record, x, z, held => held.Piece != thing)) is { } height)
                    heights[thing] = heights.TryGetValue(thing, out var known) ? Math.Min(known, height) : height;
        }
        return heights;
    }

    /// <summary>A subject's height difference to the blocks under it in each column of its footprint that has any.</summary>
    public static IReadOnlyDictionary<Column, int> Local(WorldProvenance record, Subject subject)
    {
        var heights = new Dictionary<Column, int>();
        var own = subject.BlocksIn(record);
        foreach (var (cell, courses) in own)
        {
            if (OverOthers(courses, Subject.Others(record, cell, own)) is { } height) heights[cell] = height;
        }
        return heights;
    }

    private static int? OverOthers(CourseSet own, CourseSet others) =>
        others.Intersect(CourseSet.Span(0, own.Lowest - 1)) is { IsEmpty: false } under ? own.Lowest - under.Highest - 1 : null;

    /// <summary>For each column beside a subject's footprint, how far the highest other block there lies below the subject's top.</summary>
    public static IReadOnlyDictionary<Column, int?> Beside(WorldProvenance record, Subject subject)
    {
        var own = subject.BlocksIn(record);
        var beside = new Dictionary<Column, int?>();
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
    public static IReadOnlyList<int?> Across(WorldProvenance record, IReadOnlyList<Column> line, int reach)
    {
        var across = new List<int?>(line.Count);
        for (var i = 0; i < line.Count; i++)
        {
            var (back, ahead) = (line[Math.Max(0, i - Heading)], line[Math.Min(line.Count - 1, i + Heading)]);
            var (dx, dz) = (ahead.X - back.X, ahead.Z - back.Z);
            var length = Math.Sqrt(dx * dx + dz * dz);
            if (length == 0) { across.Add(null); continue; }
            var left = Side(line[i], -dz / length * reach, dx / length * reach);
            var right = Side(line[i], dz / length * reach, -dx / length * reach);
            across.Add(left is { } high && right is { } low ? high - low : null);
        }
        return across;

        int? Side(Column cell, double dx, double dz) =>
            new Column(cell.X, cell.Z).Centre is var centre && Column.Holding(centre[0] + dx, centre[1] + dz) is var side
                ? Ground(record, side.X, side.Z)?.Standing : null;
    }

    /// <summary>Along a line, each station's top less the one before: the subject's own top, else the ground's.</summary>
    public static IReadOnlyList<int?> Along(WorldProvenance record, Subject subject, IReadOnlyList<Column> line)
    {
        var own = subject.BlocksIn(record);
        int? Top(Column cell) => own.TryGetValue(cell, out var courses) ? courses.Highest + 1 : Ground(record, cell.X, cell.Z)?.Standing;
        var along = new List<int?>(line.Count);
        for (var i = 0; i < line.Count; i++)
            along.Add(i > 0 && Top(line[i]) is { } here && Top(line[i - 1]) is { } before ? here - before : null);
        return along;
    }

    private const int Heading = 2;

    /// <summary>The highest ground block of a column under course <paramref name="below"/>, or null where the column has none.</summary>
    public static GroundHeight? Ground(WorldProvenance record, int x, int z, int below = int.MaxValue)
    {
        GroundHeight? highest = null;
        foreach (var held in record.StackAt(x, z))
        {
            if (!held.Piece.OfTheGround) continue;
            var top = (below >= CourseSet.Height ? held.Courses : held.Courses.Intersect(CourseSet.Span(0, below - 1))).Highest;
            if (top > (highest?.Top ?? -1)) highest = new(top, held.Piece);
        }
        return highest;
    }

    /// <summary>The lowest course of the unbroken ground that ends in a column's highest ground block under course <paramref name="below"/>, or null for no ground.</summary>
    public static int? GroundFoot(WorldProvenance record, int x, int z, int below = int.MaxValue) =>
        Ground(record, x, z, below) is not { } ground ? null
        : record.StackAt(x, z).Where(held => held.Piece.OfTheGround).Aggregate(default(CourseSet), (all, held) => all.Union(held.Courses))
            .Runs().First(run => run.Floor <= ground.Top && ground.Top <= run.TopCourse).Floor;

    /// <summary>Every thing whose height difference to the ground is at least <paramref name="blocks"/>.</summary>
    public static IReadOnlySet<PieceId> AtLeast(WorldProvenance record, int blocks) =>
        OfThings(record).Where(entry => entry.Value >= blocks).Select(entry => entry.Key).ToHashSet();

    /// <summary>The piece owning a column's highest course among those standing on the ground in <paramref name="record"/>.</summary>
    /// <param name="without">The piece kind looked past.</param>
    public static Func<int, int, ColumnPiece?> TopOnGround(WorldProvenance record, string without)
    {
        var clear = AtLeast(record, 1);
        return (x, z) => record.TopAt(x, z, held => held.Piece.OfTheGround || (held.Piece.Kind != without && !clear.Contains(held.Piece)));
    }

    /// <summary>Each column's courses owned by things at least <paramref name="blocks"/> over the ground.</summary>
    public static IReadOnlyDictionary<Column, CourseSet> Floating(WorldProvenance record, int blocks)
    {
        var clear = AtLeast(record, blocks);
        return record.Every.Where(entry => !entry.Held.Piece.OfTheGround && clear.Contains(entry.Held.Piece))
            .GroupBy(entry => entry.Cell, entry => entry.Held.Courses)
            .ToDictionary(cell => cell.Key, cell => cell.Aggregate((all, courses) => all.Union(courses)));
    }
}
