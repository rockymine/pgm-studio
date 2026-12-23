using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>The distance between things in space, read off the blocks the build record says each owns.</summary>
public static class Distance
{
    /// <summary>The least columns between a rectangle and the edge of the one it lies in; negative where it reaches past.</summary>
    public static int ToEdge(StatedRect inner, StatedRect outer) => outer.Rect.MarginRound(inner.Rect);

    /// <summary>How much farther from the mirror's centre a thing stands than a region's middle, along its longer side.</summary>
    public static double Behind(StatedRect thing, StatedRect region, Fold mirror)
    {
        var (at, middle, centre) = region.Rect.Depth >= region.Rect.Width
            ? (thing.Middle.Z, region.Middle.Z, mirror.CenterZ) : (thing.Middle.X, region.Middle.X, mirror.CenterX);
        return Math.Abs(at - centre) - Math.Abs(middle - centre);
    }

    /// <summary>How two things lie to each other: the steps, the straight distance and the faces between their blocks.</summary>
    public static BlockRelation Between(WorldProvenance record, PieceId first, PieceId second) =>
        BlockRelation.Of(record.BlocksOf(first), record.BlocksOf(second));

    /// <summary>The fewest steps from <paramref name="subject"/> to a block outside it, or null beyond <paramref name="within"/>.</summary>
    public static int? ToNearest(WorldProvenance record, Subject subject, int within)
    {
        var own = subject.BlocksIn(record);
        int? nearest = null;
        foreach (var ((x, z), courses) in own)
            for (var acrossX = -within; acrossX <= within; acrossX++)
                for (var acrossZ = -within; acrossZ <= within; acrossZ++)
                {
                    var plan = Math.Max(Math.Abs(acrossX), Math.Abs(acrossZ));
                    if (nearest is { } best && plan >= best) continue;
                    var others = Subject.Others(record, (x + acrossX, z + acrossZ), own);
                    if (others.IsEmpty) continue;
                    var reach = Math.Max(plan, courses.NearestTo(others));
                    if (reach <= within && (nearest is not { } known || reach < known)) nearest = reach;
                }
        return nearest;
    }

    /// <summary>The fewest blocks walked from where a player stands at <paramref name="first"/> to where one stands at <paramref name="second"/>, or null.</summary>
    public static int? Walked(Space space, Subject first, Subject second) =>
        space.Ground is { } ground && space.SeatOf(first) is { } from && space.SeatOf(second) is { } to
            ? Walk.Between(from, to, ground)?.Cost.Distance
            : null;

    /// <summary>How far the middle of <paramref name="inner"/> lies up each axis from the middle of <paramref name="around"/>, in blocks.</summary>
    public static (double AlongX, double AlongZ) OffMiddle(ColumnRect around, ColumnRect inner) =>
        (Alignment.Of(around.X, inner.X).OffCentre / 2.0, Alignment.Of(around.Z, inner.Z).OffCentre / 2.0);

    /// <summary>The columns of <paramref name="subject"/> that share a side with a column of <paramref name="others"/>.</summary>
    public static IReadOnlyList<(int X, int Z)> Beside(WorldProvenance record, Subject subject, IReadOnlySet<(int X, int Z)> others) =>
        [.. subject.BlocksIn(record).Keys.Where(cell => ((Column)cell).Beside().Any(near => others.Contains(near))).Order()];

    /// <summary>The nearest column holding <paramref name="against"/> across the plan, or null beyond <paramref name="within"/>.</summary>
    public static Nearest? Across(Space space, Subject subject, string against, int within) =>
        Extent.Box(space.Record, subject) is { } own && Extent.Box(space.Record, subject.Thing()) is { } whole
            ? Across([.. subject.BlocksIn(space.Record).Keys.Order().Select(cell => (Column)cell)],
                space.Holding(against, CourseSet.Span(own.MinY, whole.LastY)), within)
            : null;

    /// <summary>The nearest column to any of <paramref name="from"/> that <paramref name="holding"/> counts, or null beyond <paramref name="within"/>.</summary>
    public static Nearest? Across(IReadOnlyList<Column> from, Func<Column, (bool Holds, PieceId? Piece)> holding, int within)
    {
        Nearest? nearest = null;
        foreach (var column in from)
            if (column.NearestWithin(nearest is { } known ? known.Columns - 1 : within, near => holding(near).Holds) is { } found)
                nearest = new Nearest(column.StepsTo(found), found, holding(found).Piece);
        return nearest;
    }

    /// <summary>The first piece of <paramref name="kind"/> that <paramref name="thing"/> shares a block or a face with, and where, or null.</summary>
    public static (PieceId Piece, (int X, int Y, int Z) At)? Touching(Space space, PieceId thing, string kind)
    {
        var (record, before) = (space.Record, space.Record.Before);
        foreach (var (cell, own) in record.BlocksOf(thing).OrderBy(column => column.Key))
            foreach (var near in ((Column)cell).Beside().Prepend(cell))
            {
                var reach = near == (Column)cell ? own.Union(own.Up()).Union(own.Down()) : own;
                var standing = record.StackAt(near.X, near.Z).Concat(before == record ? [] : before.StackAt(near.X, near.Z));
                foreach (var held in standing)
                    if (held.Piece.Kind == kind && held.Piece != thing && held.Courses.Intersect(reach) is { IsEmpty: false } met)
                        return (held.Piece, (near.X, met.Lowest, near.Z));
            }
        return null;
    }

    /// <summary>Whether a block carries what lies on it: ground, a schematic or an enclosure.</summary>
    public static bool Carries(RecordedBlock? block) => block is { Piece: var piece } && Carries(piece);

    /// <summary>Whether a piece carries what lies on it: ground, a schematic or an enclosure.</summary>
    public static bool Carries(PieceId piece) => piece is { OfTheGround: true } or { Kind: PieceKinds.Schematic or PieceKinds.Enclosure };

    /// <summary>The places to stand on each drawn shape, on land that holds a place walked to from a spawn.</summary>
    public static IReadOnlyDictionary<PieceId, List<WalkPlace>> Standing(Space space, WalkGround ground)
    {
        var land = Columns.Of(ground.Ground.Select(place => (Column)place.Cell).Distinct()).Reached(space.Walked.Select(place => (Column)place.Cell));
        return ground.Ground
            .Select(place => (Place: place, Owner: space.Record.BlockAt(place.X, place.Y - 1, place.Z)?.Piece))
            .Where(standing => standing.Owner is { Kind: PieceKinds.Shape } && land.Contains(standing.Place.Cell))
            .GroupBy(standing => standing.Owner!.Value, standing => standing.Place).ToDictionary(shape => shape.Key, shape => shape.ToList());
    }

    /// <summary>Every face-joined group of carrying blocks with no face path to the floor through carrying blocks.</summary>
    public static IReadOnlyList<Unheld> Unheld(VoxelWorld world, WorldProvenance record, Func<RecordedBlock?, bool> carries)
    {
        if (world.ChunkBounds is not { } bounds) return [];
        int width = bounds.MaxX - bounds.MinX + 1, depth = bounds.MaxZ - bounds.MinZ + 1;
        const int height = VoxelWorld.MaxHeight;
        const byte carrying = 1, held = 2, grouped = 3;
        var state = new byte[width * depth * height];
        int At(int x, int y, int z) => ((x - bounds.MinX) * depth + (z - bounds.MinZ)) * height + y;
        bool Inside(int x, int y, int z) =>
            x >= bounds.MinX && x <= bounds.MaxX && z >= bounds.MinZ && z <= bounds.MaxZ && y >= 0 && y < height;
        var floor = new Queue<(int X, int Y, int Z)>();
        for (var x = bounds.MinX; x <= bounds.MaxX; x++)
            for (var z = bounds.MinZ; z <= bounds.MaxZ; z++)
                for (var y = 0; y < height; y++)
                {
                    var (id, _) = world.GetBlock(x, y, z);
                    if (id == Blocks.Air || Blocks.Is(id, BlockTag.Liquid) || (y > 0 && !carries(record.BlockAt(x, y, z)))) continue;
                    state[At(x, y, z)] = y == 0 ? held : carrying;
                    if (y == 0) floor.Enqueue((x, y, z));
                }
        Spread(floor, held, null);

        var groups = new List<Unheld>();
        for (var x = bounds.MinX; x <= bounds.MaxX; x++)
            for (var z = bounds.MinZ; z <= bounds.MaxZ; z++)
                for (var y = 1; y < height; y++)
                {
                    if (state[At(x, y, z)] != carrying) continue;
                    var blocks = new List<(int X, int Y, int Z)>();
                    state[At(x, y, z)] = grouped;
                    Spread(new Queue<(int X, int Y, int Z)>([(x, y, z)]), grouped, blocks);
                    groups.Add(new(blocks, blocks.Any(block => Around(block).Any(near =>
                        Inside(near.X, near.Y, near.Z) && state[At(near.X, near.Y, near.Z)] == held))));
                }
        return groups;

        void Spread(Queue<(int X, int Y, int Z)> open, byte mark, List<(int X, int Y, int Z)>? reached)
        {
            while (open.TryDequeue(out var block))
            {
                reached?.Add(block);
                foreach (var (acrossX, acrossY, acrossZ) in Faces)
                {
                    var (x, y, z) = (block.X + acrossX, block.Y + acrossY, block.Z + acrossZ);
                    if (!Inside(x, y, z) || state[At(x, y, z)] != carrying) continue;
                    state[At(x, y, z)] = mark;
                    open.Enqueue((x, y, z));
                }
            }
        }
    }

    private static readonly (int, int, int)[] Faces = [(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)];

    private static IEnumerable<(int X, int Y, int Z)> Around((int X, int Y, int Z) block)
    {
        for (var acrossX = -1; acrossX <= 1; acrossX++)
            for (var acrossY = -1; acrossY <= 1; acrossY++)
                for (var acrossZ = -1; acrossZ <= 1; acrossZ++)
                    if (Math.Abs(acrossX) + Math.Abs(acrossY) + Math.Abs(acrossZ) >= 2)
                        yield return (block.X + acrossX, block.Y + acrossY, block.Z + acrossZ);
    }
}
