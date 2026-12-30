using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>The distance between pieces in space, read off the blocks the build record says each owns.</summary>
public static class Distance
{
    /// <summary>The straight distance from a start to the nearest other one and that one, or null without another.</summary>
    public static (double Blocks, Subject Other)? ToNearestStart(Space space, Subject start)
    {
        if (space.StartOf(start) is not { } own) return null;
        var others = space.Placed.Where(placed => placed.Subject.Piece?.Kind == start.Piece?.Kind && placed.Subject.Piece != start.Piece)
            .Select(placed => (Blocks: ((Vec3)space.StartOf(placed.Subject)!.Point - own.Point).Length, placed.Subject))
            .OrderBy(other => other.Blocks).ToList();
        return others.Count == 0 ? null : (others[0].Blocks, others[0].Subject);
    }

    /// <summary>The least columns between a rectangle and the edge of the one it lies in; negative where it reaches past.</summary>
    public static int ToEdge(StatedRect inner, StatedRect outer) => outer.Rect.MarginRound(inner.Rect);

    /// <summary>How much farther from the mirror's centre a piece stands than a region's middle, along its longer side.</summary>
    public static double Behind(StatedRect piece, StatedRect region, Fold mirror)
    {
        var (at, middle, centre) = LongerAlongZ(region)
            ? (piece.Middle.Z, region.Middle.Z, mirror.CentreZ) : (piece.Middle.X, region.Middle.X, mirror.CentreX);
        return Math.Abs(at - centre) - Math.Abs(middle - centre);
    }

    /// <summary>Whether the longer side of <paramref name="region"/> runs along z, as for a square.</summary>
    public static bool LongerAlongZ(StatedRect region) => region.Rect.Depth >= region.Rect.Width;

    /// <summary>How two pieces lie to each other: the steps, the straight distance and the faces between their blocks.</summary>
    public static BlockRelation Between(WorldProvenance record, PieceId first, PieceId second) =>
        BlockRelation.Of(record.WholeOf(first), record.WholeOf(second));

    /// <summary>The fewest steps from <paramref name="subject"/> to a block outside it, or null beyond <paramref name="within"/>.</summary>
    public static int? ToNearest(WorldProvenance record, Subject subject, int within)
    {
        var own = subject.BlocksIn(record);
        int? nearest = null;
        foreach (var (cell, courses) in own)
        {
            Column column = cell;
            foreach (var near in column.Within(within).Cells())
            {
                var plan = column.StepsTo(near);
                if (nearest is { } best && plan >= best) continue;
                var others = Subject.Others(record, near, own);
                if (others.IsEmpty) continue;
                var reach = Math.Max(plan, courses.NearestTo(others));
                if (reach <= within && (nearest is not { } known || reach < known)) nearest = reach;
            }
        }
        return nearest;
    }

    /// <summary>The shortest walk from where a player stands at <paramref name="first"/> to where one stands at <paramref name="second"/>, or null.</summary>
    public static int? Walked(Space space, Subject first, Subject second) =>
        space.Ground is { } ground && space.SeatOf(first) is { } from && space.SeatOf(second) is { } to
            ? Walks.Between(from, to, ground, MeasureWay.ShortestWalk)?.Cost.Distance
            : null;

    /// <summary>How far the middle of <paramref name="inner"/> lies up each axis from the middle of <paramref name="around"/>, in blocks.</summary>
    public static (double AlongX, double AlongZ) OffMiddle(ColumnRect around, ColumnRect inner) =>
        (Alignment.Of(around.X, inner.X).OffCentre / 2.0, Alignment.Of(around.Z, inner.Z).OffCentre / 2.0);

    /// <summary>The columns of <paramref name="subject"/> that share a side with a column of <paramref name="others"/>.</summary>
    public static IReadOnlyList<Column> Beside(WorldProvenance record, Subject subject, IReadOnlySet<Column> others) =>
        [.. subject.BlocksIn(record).Keys.Where(cell => cell.Beside().Any(near => others.Contains(near))).Order()];

    /// <summary>The nearest column holding <paramref name="against"/>, by steps across the plan, or null beyond <paramref name="within"/>.</summary>
    public static Nearest? Across(Space space, Subject subject, Other against, int within) =>
        Over(space, subject) is { } courses
            ? Across([.. subject.BlocksIn(space.Record).Keys.Order()], space.Holding(against, courses, subject.Piece, LowestSeen(space.Record, subject)), within)
            : null;

    /// <summary>How far down does a subject look for others: 0, or short of its bottom where raised.</summary>
    public static int LowestSeen(WorldProvenance record, Subject subject) =>
        subject.Piece is { } piece && record.Listed(piece)?.Settings is IStatedHeight { Height.Raised: true } && Extent.Box(record, subject) is { } own
            ? Space.LookedDownTo(true, own.MinY) : 0;

    /// <summary>The courses from the ground under a subject to the top of its piece, or null without a block.</summary>
    public static CourseSet? Over(Space space, Subject subject)
    {
        if (Extent.Box(space.Record, subject) is not { } own || Extent.Box(space.Record, subject.OnePiece()) is not { } whole) return null;
        var lowest = space.Surface is not { } surface ? own.MinY
            : subject.BlocksIn(space.Record).Keys.Where(surface.ContainsKey).Select(column => surface[column]).DefaultIfEmpty(own.MinY).Min();
        return CourseSet.Span(Math.Min(lowest, whole.LastY), whole.LastY);
    }

    /// <summary>The nearest column to any of <paramref name="from"/> that <paramref name="holding"/> counts, or null beyond <paramref name="within"/>.</summary>
    public static Nearest? Across(IReadOnlyList<Column> from, Func<Column, (bool Holds, PieceId? Piece)> holding, int within)
    {
        Nearest? nearest = null;
        var asked = new Dictionary<Column, (bool Holds, PieceId? Piece)>();
        foreach (var column in from)
            if (column.NearestWithin(nearest is { } known ? known.Columns - 1 : within, near => Held(near).Holds) is { } found)
                nearest = new Nearest(column.StepsTo(found), found, Held(found).Piece);
        return nearest;

        (bool Holds, PieceId? Piece) Held(Column column) =>
            asked.TryGetValue(column, out var said) ? said : asked[column] = holding(column);
    }

    /// <summary>The first piece of <paramref name="kind"/> that <paramref name="piece"/> shares a block or a face with, and where, or null.</summary>
    /// <param name="space">What may be read.</param>
    /// <param name="piece">The piece asked.</param>
    /// <param name="kind">The kind of the other piece, or its use.</param>
    public static (PieceId Piece, BlockPlace At)? Touching(Space space, PieceId piece, string kind)
    {
        var (record, before) = (space.Record, space.Record.Before);
        foreach (var (cell, own) in record.WholeOf(piece).OrderBy(column => column.Key))
        {
            foreach (var near in cell.Beside().Prepend(cell))
            {
                var reach = near == cell ? own.Union(own.Up()).Union(own.Down()) : own;
                var standing = record.StackAt(near.X, near.Z).Concat(before == record ? [] : before.StackAt(near.X, near.Z));
                foreach (var held in standing)
                    if (record.WholePieceOf(held.Piece) is var other && record.Is(other, kind) && other != piece && held.Courses.Intersect(reach) is { IsEmpty: false } met)
                        return (other, (near.X, met.Lowest, near.Z));
            }
        }
        return null;
    }

    /// <summary>Whether a piece carries what lies on it: ground, or one of the pieces <paramref name="carrying"/>.</summary>
    public static bool Carries(WorldProvenance record, PieceId piece, Other carrying) => piece.OfTheGround || carrying.Names(record, piece);

    /// <summary>Whether every block is of a piece that floats and one lies on water or lava.</summary>
    public static bool RestsOnLiquid(VoxelWorld world, WorldProvenance record, IReadOnlyList<BlockPlace> blocks) =>
        blocks.All(block => record.BlockAt(block.X, block.Y, block.Z)?.Piece.Floats == true)
        && blocks.Any(block => BlockRead.Of(world, block.X, block.Y - 1, block.Z).Is(BlockTag.Liquid));

    /// <summary>The places to stand on each piece, on land that holds a place walked to from a spawn.</summary>
    public static IReadOnlyDictionary<PieceId, List<WalkPlace>> Standing(Space space, WalkGround ground)
    {
        var land = Columns.Of(ground.Ground.Select(place => (Column)place.Cell).Distinct()).Reached(space.Walked.Select(place => (Column)place.Cell));
        return ground.Ground
            .Select(place => (Place: place, Owner: space.Record.BlockAt(place.X, place.Y - 1, place.Z)?.Piece))
            .Where(standing => standing.Owner is not null && land.Contains(standing.Place.Cell))
            .GroupBy(standing => standing.Owner!.Value, standing => standing.Place).ToDictionary(piece => piece.Key, piece => piece.ToList());
    }

    /// <summary>Every face-joined group of carrying blocks with no face path to the floor through carrying blocks.</summary>
    public static IReadOnlyList<Unheld> Unheld(VoxelWorld world, WorldProvenance record, Func<RecordedBlock?, bool> carries)
    {
        return world.ChunkBounds is { } bounds ? Unheld(bounds, Carried()) : [];

        IEnumerable<(int X, int Z, int YBottom, int YTopCourse)> Carried()
        {
            foreach (var (x, z, runs) in WorldColumns.Of(world))
                foreach (var run in runs.Where(run => !Blocks.Is(run.BlockId, BlockTag.Liquid)))
                    for (var y = run.YBottom; y <= run.YTopCourse; y++)
                        if (y == 0 || carries(record.BlockAt(x, y, z))) yield return (x, z, y, y);
        }
    }

    /// <summary>Every face-joined group of filled courses with no face path to course 0.</summary>
    /// <param name="bounds">The columns that hold every run.</param>
    /// <param name="filled">The courses that carry, run by run.</param>
    public static IReadOnlyList<Unheld> Unheld(ColumnRect bounds, IEnumerable<(int X, int Z, int YBottom, int YTopCourse)> filled)
    {
        const int height = VoxelWorld.MaxHeight;
        const byte carrying = 1, held = 2, grouped = 3;
        var state = new byte[bounds.Area * height];
        int At(int x, int y, int z) => bounds.IndexOf((x, z)) * height + y;
        bool Inside(int x, int y, int z) => bounds.Contains(x, z) && y is >= 0 and < height;
        var floor = new List<BlockPlace>();
        foreach (var (x, z, bottom, top) in filled)
            for (var y = Math.Max(bottom, 0); y <= Math.Min(top, height - 1); y++)
            {
                state[At(x, y, z)] = y == 0 ? held : carrying;
                if (y == 0) floor.Add((x, y, z));
            }
        foreach (var _ in BlockMass.Reached(floor, Taking(held))) { }

        var groups = new List<Unheld>();
        foreach (var (x, z) in bounds.CellsAlongZ())
            for (var y = 1; y < height; y++)
            {
                if (state[At(x, y, z)] != carrying) continue;
                state[At(x, y, z)] = grouped;
                List<BlockPlace> blocks = [.. BlockMass.Reached([(x, y, z)], Taking(grouped))];
                groups.Add(new(blocks, blocks.Any(block => BlockStep.Corners.Select(step => step.From(block)).Any(near =>
                    Inside(near.X, near.Y, near.Z) && state[At(near.X, near.Y, near.Z)] == held))));
            }
        return groups;

        Func<BlockPlace, bool> Taking(byte mark) => next =>
        {
            var (x, y, z) = next;
            if (!Inside(x, y, z) || state[At(x, y, z)] != carrying) return false;
            state[At(x, y, z)] = mark;
            return true;
        };
    }
}
