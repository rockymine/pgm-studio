using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>The height difference of a piece to the ground: from its lowest block down to the highest block another piece owns under it.</summary>
public static class HeightDifference
{
    /// <summary>The least blocks between the lowest and the highest of a piece for it to count as climbing.</summary>
    public const int ClimbingLeast = 2;

    /// <summary>How far a stated rectangle starts over the ground, in blocks.</summary>
    public static double OverGround(StatedRect rect) => rect.Foot;

    /// <summary>How far one stated rectangle ends over another, in blocks.</summary>
    public static double OfTops(StatedRect rect, StatedRect other) => rect.Top - other.Top;

    /// <summary>How far the lowest and the highest block of a box lie over a course.</summary>
    public static (int Lowest, int Highest) OverCourse(BlockCuboid box, int course) => (box.MinY - course, box.LastY - course);

    /// <summary>For each column where a subject cut ground away over its own top, how far that ground reached over it.</summary>
    public static IReadOnlyDictionary<Column, int> CutAway(Space space, Subject subject)
    {
        var piece = subject.OnePiece();
        var cut = new Dictionary<Column, int>();
        foreach (var loss in space.Taking.GetValueOrDefault(subject.OnePiece(), []))
            if (loss.How == Taken.Removed && loss.Piece.OfTheGround && OwnCourses(space, piece, loss.Cell) is { IsEmpty: false } courses && loss.Courses.Highest > courses.Highest)
                cut[loss.Cell] = Math.Max(cut.GetValueOrDefault(loss.Cell), loss.Courses.Highest - courses.Highest);
        return cut;
    }

    /// <summary>The courses of a column that any image of <paramref name="piece"/> holds.</summary>
    internal static CourseSet OwnCourses(Space space, PieceId piece, Column cell) =>
        Extent.Held(space.Record, cell.X, cell.Z, held => held.Piece.At(0) == piece.At(0));

    /// <summary>The angle of the ground under the middle of a footprint, read across half its shorter side, in degrees.</summary>
    public static int Slope(IReadOnlyDictionary<Column, int> surface, ColumnRect footprint) =>
        SurfaceGradient.Degrees(surface, footprint.Centre.X, footprint.Centre.Z, Math.Max(SurfaceGradient.Window, footprint.ShortSide / 2));

    /// <summary>The lowest and the highest ground under <paramref name="cells"/> and the first place it is highest, or null where there is none.</summary>
    public static (int Lowest, int Highest, BlockPlace At)? Rise(IReadOnlyDictionary<Column, int> surface, IEnumerable<Column> cells)
    {
        var under = cells.Where(surface.ContainsKey).Select(cell => new BlockPlace(cell.X, surface[cell] - 1, cell.Z)).ToList();
        return under.Count == 0 ? null : (under.Min(at => at.Y) + 1, under.Max(at => at.Y) + 1, under.MaxBy(at => at.Y));
    }

    /// <summary>Every piece's height difference to the ground under its footprint, the smallest over columns with ground below.</summary>
    public static IReadOnlyDictionary<PieceId, int> OfPieces(WorldProvenance record)
    {
        var heights = new Dictionary<PieceId, int>();
        foreach (var group in record.Every.GroupBy(entry => entry.Cell))
        {
            var (x, z) = group.Key;
            foreach (var piece in group.Select(entry => entry.Held.Piece).Where(piece => !piece.OfTheGround).Distinct())
                if (OverOthers(Extent.Held(record, x, z, held => held.Piece == piece), Extent.Held(record, x, z, held => held.Piece != piece)) is { } height)
                    heights[piece] = heights.TryGetValue(piece, out var known) ? Math.Min(known, height) : height;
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
        foreach (var column in own.Keys)
            foreach (var cell in column.Beside())
            {
                if (own.ContainsKey(cell) || beside.ContainsKey(cell)) continue;
                var under = Subject.Others(record, cell, own).Intersect(CourseSet.Span(0, top));
                beside[cell] = under.IsEmpty ? null : top - under.Highest;
            }
        return beside;
    }

    /// <summary>How far to each side of a path the ground is read.</summary>
    public const int SideReach = 3;

    /// <summary>At each station of a line, the ground on its left less that on its right, below what hangs over.</summary>
    public static IReadOnlyList<int?> Across(Space space, Subject subject, IReadOnlyList<Column> line, int reach)
    {
        var standing = StandingAlong(space, subject, line);
        var across = new List<int?>(line.Count);
        for (var i = 0; i < line.Count; i++)
        {
            if (Aside(line, i) is not { } unit) { across.Add(null); continue; }
            var (here, aside) = (line[i].At(0), unit * reach);
            across.Add(Side(here + aside, standing[i]) is { } left && Side(here - aside, standing[i]) is { } right ? left - right : null);
        }
        return across;

        int? Side(Vec3 at, int? from) => Under(space, Column.Holding(at.X, at.Z), from);
    }

    /// <summary>One block to the side of a line at a station, or null where the line has no direction.</summary>
    internal static Vec3? Aside(IReadOnlyList<Column> line, int station)
    {
        var (back, ahead) = (line[Math.Max(0, station - Heading)], line[Math.Min(line.Count - 1, station + Heading)]);
        return back == ahead ? null : (ahead.At(0) - back.At(0)).Normalized.Turned(0.25);
    }

    /// <summary>At each station, the course over the subject's own top block, else over the ground, under any that hangs overhead.</summary>
    public static IReadOnlyList<int?> StandingAlong(Space space, Subject subject, IReadOnlyList<Column> line)
    {
        var own = subject.BlocksIn(space.Record);
        var standing = new List<int?>(line.Count);
        int? before = line.Where(own.ContainsKey).Select(cell => (int?)own[cell].Highest + 1).FirstOrDefault();
        foreach (var cell in line)
        {
            int? laid = own.TryGetValue(cell, out var courses) ? courses.Highest + 1 : null;
            standing.Add(OnABridge(space, cell, laid, before) ?? laid ?? Under(space, cell, before));
            before = standing[^1] ?? before;
        }
        return standing;
    }

    private static int? Under(Space space, Column column, int? from)
    {
        var standing = Standing(space, column);
        for (var foot = GroundFoot(space.Record, column.X, column.Z);
             foot > from && Ground(space.Record, column.X, column.Z, foot.Value) is { } lower;
             foot = GroundFoot(space.Record, column.X, column.Z, foot.Value))
            if (foot - lower.Standing >= Walk.Headroom) standing = lower.Standing;
        return standing;
    }

    /// <summary>Along a line, the course a player stands in at each station less the one before (<see cref="StandingAlong"/>).</summary>
    public static IReadOnlyList<int?> Along(Space space, Subject subject, IReadOnlyList<Column> line)
    {
        var standing = StandingAlong(space, subject, line);
        return [.. standing.Select((here, station) => station > 0 ? here - standing[station - 1] : null)];
    }

    /// <summary>The course stood in on a bridge, or null where the road's block is nearer.</summary>
    /// <param name="laid">The course over the road's block, or null.</param>
    /// <param name="before">The course stood in at the station before, or null.</param>
    internal static int? OnABridge(Space space, Column column, int? laid, int? before)
    {
        if (space.World is not { } world || (before ?? laid) is not { } from) return null;
        var bridge = space.Record.StackAt(column.X, column.Z)
            .Where(held => space.Record.Is(space.Record.WholePieceOf(held.Piece), StatedRecipes.Bridge))
            .SelectMany(held => held.Courses.Courses()).Select(course => course + 1).ToHashSet();
        if (bridge.Count == 0) return null;
        return bridge.Concat(laid is { } own ? [own] : []).Where(Open).Select(course => (int?)course)
            .OrderBy(course => Math.Abs(course!.Value - from)).ThenBy(course => course == laid ? 0 : 1).FirstOrDefault() is { } nearest && nearest != laid ? nearest : null;

        bool Open(int course) => Enumerable.Range(course, Walk.Headroom).All(y => !BlockRead.Of(world, column.X, y, column.Z).InTheWay && !BlockRead.Of(world, column.X, y, column.Z).Is(BlockTag.Liquid));
    }

    /// <summary>The course over a column's ground and any floor laid into it, null without a surface.</summary>
    /// <param name="below">The course the ground is read under.</param>
    public static int? Standing(Space space, Column column, int below = int.MaxValue)
    {
        if (space.Surface is null || Ground(space.Record, column.X, column.Z, below) is not { } ground) return null;
        var held = Extent.Held(space.Record, column.X, column.Z);
        var top = space.Surface.TryGetValue(column, out var shaped) ? shaped - 1 : -1;
        while (top > ground.Top && !Solid(top)) top--;
        if (top <= ground.Top) return ground.Standing;
        var floor = space.Record.StackAt(column.X, column.Z).First(piece => piece.Courses.Contains(top));
        return floor.Courses.Contains(top + 1) && Solid(top + 1) ? ground.Standing : top + 1;

        bool Solid(int course) => held.Contains(course) && (space.World is null || !BlockRead.Of(space.World, column.X, course, column.Z).Is(BlockTag.Liquid));
    }

    /// <summary>The course over what still stands of ground that was shaped up to <paramref name="shaped"/>, or null for nothing.</summary>
    /// <param name="shaped">The first course over the ground before it was cut.</param>
    public static int? LeftOf(WorldProvenance record, Column column, int shaped) =>
        Extent.Held(record, column.X, column.Z).Intersect(CourseSet.Span(0, shaped - 1)) is { IsEmpty: false } left
            ? left.Highest + 1 : null;

    /// <summary>The course over what is left of a column's drawn ground, under any fluid, or null where cut away.</summary>
    public static int? LeftOf(Space space, Column column)
    {
        if (space.Surface is null || !space.Surface.TryGetValue(column, out var shaped)) return null;
        if (!space.Record.StackAt(column.X, column.Z).Any()) return shaped;
        if (LeftOf(space.Record, column, shaped) is not { } left) return null;
        if (left == shaped && !(space.World is { } world && BlockRead.Of(world, column.X, left - 1, column.Z).Is(BlockTag.Liquid))) return shaped;
        return Standing(space, column, below: shaped) ?? left;
    }

    /// <summary>At each station, the course stood in: ground left or a storey, passing under what hangs overhead.</summary>
    /// <param name="laid">The courses a layer laid in each column.</param>
    public static IReadOnlyList<int?> StandingAlong(Space space, IReadOnlyList<Column> line, IReadOnlyDictionary<Column, CourseSet>? laid = null)
    {
        var standing = new List<int?>(line.Count);
        int? before = null;
        foreach (var cell in line)
        {
            var left = LeftOf(space, cell);
            var over = Under(space, cell, before ?? left);
            var ground = left is { } course && (over is null || over <= course) ? course : over;
            standing.Add(laid is not null && laid.TryGetValue(cell, out var courses) ? Storey(space, cell, courses, ground, before) : ground);
            before = standing[^1] ?? before;
        }
        return standing;
    }

    private static int? Storey(Space space, Column column, CourseSet laid, int? ground, int? before)
    {
        var held = Extent.Held(space.Record, column.X, column.Z);
        var cut = space.Record.StackAt(column.X, column.Z).Any();
        var solid = default(CourseSet);
        foreach (var course in laid.Courses())
            if ((!cut || held.Contains(course)) && !(space.World is { } world && BlockRead.Of(world, column.X, course, column.Z).Is(BlockTag.Liquid)))
                solid = solid.Union(CourseSet.Span(course, course));
        var places = Walk.Standing([.. solid.Runs()], []).Select(place => place.Top).Where(top => ground is null || top > ground).ToList();
        if (ground is { } open && !solid.Contains(open) && !solid.Contains(open + 1)) places.Add(open);
        if (before is not { } from) return ground ?? (places.Count > 0 ? places.Max() : null);
        var reached = places.Where(top => top - from <= Step.OneBlockClimb).OrderBy(top => Math.Abs(top - from)).ThenByDescending(top => top).ToList();
        if (reached.Count > 0) return reached[0];
        return ground is null || places.Count == 0 ? ground : places.Min();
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

    /// <summary>The lowest course of the unbroken ground under the block <see cref="Ground"/> answers, or null for none.</summary>
    public static int? GroundFoot(WorldProvenance record, int x, int z, int below = int.MaxValue) =>
        Ground(record, x, z, below) is not { } ground ? null
        : record.StackAt(x, z).Where(held => held.Piece.OfTheGround).Aggregate(default(CourseSet), (all, held) => all.Union(held.Courses))
            .Runs().First(run => run.Floor <= ground.Top && ground.Top <= run.TopCourse).Floor;

    /// <summary>Every piece whose height difference to the ground is at least <paramref name="blocks"/>.</summary>
    public static IReadOnlySet<PieceId> AtLeast(WorldProvenance record, int blocks) =>
        OfPieces(record).Where(entry => entry.Value >= blocks).Select(entry => entry.Key).ToHashSet();

    /// <summary>The piece owning a column's highest course among those standing on the ground in <paramref name="record"/>.</summary>
    /// <param name="without">The piece kind looked past.</param>
    public static Func<int, int, ColumnPiece?> TopOnGround(WorldProvenance record, string without)
    {
        var clear = AtLeast(record, 1);
        return (x, z) => record.TopAt(x, z, held => held.Piece.OfTheGround || (held.Piece.Kind != without && !clear.Contains(held.Piece)));
    }

    /// <summary>Each column's courses owned by pieces at least <paramref name="blocks"/> over the ground.</summary>
    /// <param name="without">The piece kinds left out, or null for none.</param>
    public static IReadOnlyDictionary<Column, CourseSet> Floating(WorldProvenance record, int blocks, IReadOnlyCollection<string>? without = null)
    {
        var clear = AtLeast(record, blocks);
        return record.Every.Where(entry => !entry.Held.Piece.OfTheGround && clear.Contains(entry.Held.Piece)
                                           && without?.Contains(entry.Held.Piece.Kind) != true)
            .GroupBy(entry => entry.Cell, entry => entry.Held.Courses)
            .ToDictionary(cell => cell.Key, cell => cell.Aggregate((all, courses) => all.Union(courses)));
    }
}
