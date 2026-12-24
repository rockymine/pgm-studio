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
    /// <summary>The least columns between a rectangle and the edge of the one it lies in; negative where it reaches past.</summary>
    public static int ToEdge(StatedRect inner, StatedRect outer) => outer.Rect.MarginRound(inner.Rect);

    /// <summary>How much farther from the mirror's centre a piece stands than a region's middle, along its longer side.</summary>
    public static double Behind(StatedRect piece, StatedRect region, Fold mirror)
    {
        var (at, middle, centre) = LongerAlongZ(region)
            ? (piece.Middle.Z, region.Middle.Z, mirror.CenterZ) : (piece.Middle.X, region.Middle.X, mirror.CenterX);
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
        Over(space, subject) is { } courses ? Across([.. subject.BlocksIn(space.Record).Keys.Order()], space.Holding(against, courses, subject.Piece), within) : null;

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
        foreach (var column in from)
            if (column.NearestWithin(nearest is { } known ? known.Columns - 1 : within, near => holding(near).Holds) is { } found)
                nearest = new Nearest(column.StepsTo(found), found, holding(found).Piece);
        return nearest;
    }

    /// <summary>The farthest move <see cref="Clear"/> looks for, in blocks.</summary>
    public const int ClearReach = 32;

    /// <summary>The shortest straight move at the same height that parts a piece from every other of <paramref name="kind"/>, or null.</summary>
    public static (Side Side, int Blocks)? Clear(Space space, PieceId piece, string kind) =>
        Enumerable.Range(1, ClearReach).SelectMany(blocks => Sides.All.Select(side => (Side: side, Blocks: blocks)))
            .Where(move => Touching(space, piece, kind, new Column(0, 0).Toward(move.Side, move.Blocks)) is null)
            .Select(move => ((Side, int)?)move).FirstOrDefault();

    /// <summary>The first piece of <paramref name="kind"/> that <paramref name="piece"/> shares a block or a face with, and where, or null.</summary>
    /// <param name="space">What may be read.</param>
    /// <param name="piece">The piece asked.</param>
    /// <param name="kind">The kind of the other piece, or its use.</param>
    /// <param name="moved">How far the piece is read from where it stands.</param>
    public static (PieceId Piece, BlockPlace At)? Touching(Space space, PieceId piece, string kind, Column moved = default)
    {
        var (record, before) = (space.Record, space.Record.Before);
        foreach (var (stood, own) in record.WholeOf(piece).OrderBy(column => column.Key))
        {
            var cell = stood.Shifted(moved.X, moved.Z);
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
        if (world.ChunkBounds is not { } bounds) return [];
        const int height = VoxelWorld.MaxHeight;
        const byte carrying = 1, held = 2, grouped = 3;
        var state = new byte[bounds.Area * height];
        int At(int x, int y, int z) => bounds.IndexOf((x, z)) * height + y;
        bool Inside(int x, int y, int z) => bounds.Contains(x, z) && y is >= 0 and < height;
        var floor = new Queue<BlockPlace>();
        foreach (var (x, z, runs) in WorldColumns.Of(world))
            foreach (var run in runs.Where(run => !Blocks.Is(run.BlockId, BlockTag.Liquid)))
                for (var y = run.YBottom; y <= run.YTopCourse; y++)
                {
                    if (y > 0 && !carries(record.BlockAt(x, y, z))) continue;
                    state[At(x, y, z)] = y == 0 ? held : carrying;
                    if (y == 0) floor.Enqueue((x, y, z));
                }
        Spread(floor, held, null);

        var groups = new List<Unheld>();
        foreach (var (x, z) in bounds.CellsAlongZ())
            for (var y = 1; y < height; y++)
            {
                if (state[At(x, y, z)] != carrying) continue;
                var blocks = new List<BlockPlace>();
                state[At(x, y, z)] = grouped;
                Spread(new Queue<BlockPlace>([(x, y, z)]), grouped, blocks);
                groups.Add(new(blocks, blocks.Any(block => BlockStep.Corners.Select(step => step.From(block)).Any(near =>
                    Inside(near.X, near.Y, near.Z) && state[At(near.X, near.Y, near.Z)] == held))));
            }
        return groups;

        void Spread(Queue<BlockPlace> open, byte mark, List<BlockPlace>? reached)
        {
            while (open.TryDequeue(out var block))
            {
                reached?.Add(block);
                foreach (var face in BlockStep.Faces)
                {
                    var (x, y, z) = face.From(block);
                    if (!Inside(x, y, z) || state[At(x, y, z)] != carrying) continue;
                    state[At(x, y, z)] = mark;
                    open.Enqueue((x, y, z));
                }
            }
        }
    }
}
