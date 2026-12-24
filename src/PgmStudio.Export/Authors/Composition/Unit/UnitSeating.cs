using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Authors.Composition;

/// <summary>Lays the boxes of a team against its hub.</summary>
/// <param name="envelope">What the board is drawn for.</param>
/// <param name="frame">The frame the team is laid in.</param>
/// <param name="rng">The draws of the board.</param>
public sealed class UnitSeating(ComposeEnvelope envelope, Frame frame, ComposeRng rng)
{
    private readonly int gap = envelope.LaneWidth;

    /// <summary>The hub and a box for each request, or null where one other than a further wool has no room.</summary>
    public IReadOnlyList<Box>? Seat(LaidHub hub, IReadOnlyList<NeighbourRequest> requests)
    {
        var boxes = new List<Box> { hub.Box };
        foreach (var request in requests)
        {
            var side = request.Side.On(frame);
            if (hub.Ground(side).Count == 0) return null;
            var box = request.Role == TeamRoles.FrontLine ? FrontLine(hub, request, side, boxes)
                : request.DocksByItsEntry ? ByEntry(hub, request, side, boxes) ?? Whole(hub, request.Compact(envelope), side, boxes)
                : Whole(hub, request, side, boxes);
            if (box is not null) boxes.Add(box);
            else if (request.Role != TeamRoles.Wool || boxes.All(seated => seated.Role != TeamRoles.Wool)) return null;
        }
        return boxes;
    }

    private Box? Whole(LaidHub hub, NeighbourRequest request, Side side, List<Box> boxes)
    {
        var along = request.Size.Along;
        var length = hub.Length(side);
        int? seat = null;
        if (request.Toward is { } toward)
        {
            var end = toward.On(frame) is Side.North or Side.West ? along / 2.0 : length - along / 2.0;
            for (var slack = 1; seat is null && slack <= Math.Max(1, (length - along) / 2); slack++)
                seat = Draw(Near(hub.Ground(side), along, end, slack), Kept(request.Size.Depth), along);
        }
        else if (request.Role == TeamRoles.Spawn && side != hub.Front && side != hub.Front.Opposite())
            seat = Draw(Near(hub.Ground(side), along, hub.Middle(side), 1), Kept(request.Size.Depth), along);
        else
            seat = Draw(hub.Ground(side), Kept(request.Size.Depth), along);

        if (seat is null && request.Role == TeamRoles.Wool)
        {
            request = request.Compact(envelope);
            seat = Draw(hub.Ground(side), Kept(request.Size.Depth), request.Size.Along);
        }
        return seat is { } at ? Laid(hub, request, side, at) : null;

        List<Span> Kept(int depth) => [.. Goals(boxes).Select(box => KeptClear(hub.Box.Rect, side, depth, box.Rect, gap)).OfType<Span>()];
    }

    private Box? FrontLine(LaidHub hub, NeighbourRequest request, Side side, List<Box> boxes)
    {
        var length = hub.Length(side);
        var past = ComposerNumbers.FrontLinePastHub.MostCells(envelope.Cell);
        var seats = Enumerable.Range(-past, Math.Max(0, length - request.Size.Along + 2 * past + 1))
            .Select(start => new FrontLineSeat(new Span(start, start + request.Size.Along), hub.Ground(side), length))
            .Where(seat => seat.PastHub <= past && seat.Meets(envelope.LaneWidth) && !seat.TouchesACorner && Clear(seat)).ToList();
        if (seats.Count == 0) return null;
        if (seats.Any(seat => seat.ClosesBays)) seats = [.. seats.Where(seat => seat.ClosesBays)];
        var chosen = rng.NextBool(ComposerNumbers.ShiftedFrontLine) ? rng.Pick(seats) : seats.MinBy(seat => seat.OffMiddle)!;
        return Laid(hub, request, side, chosen.Face.Min);

        bool Clear(FrontLineSeat seat)
        {
            var laid = Laid(hub, request, side, seat.Face.Min);
            return !Goals(boxes).Select(box => ShapeRelation.Of(box.Rect, laid.Rect)).Any(to => to.Overlaps || (seat.PastHub > 0 && to.NearerThan(gap)));
        }
    }

    private Box? ByEntry(LaidHub hub, NeighbourRequest request, Side side, List<Box> boxes)
    {
        var mouth = side.Opposite();
        var seats = new List<Box>();
        foreach (var flip in new[] { false, true })
        {
            var wool = request with { Wool = request.Wool! with { Flip = flip } };
            if (BoxFiller.EntryOn(wool.Box(request.Size.Rect(side), envelope), mouth) is not { } entry) continue;
            foreach (var ground in hub.Ground(side))
                for (var seat = ground.Min - entry.Min; seat <= ground.Max - entry.Max; seat++)
                {
                    var laid = Laid(hub, wool, side, seat);
                    if (ShapeRelation.SharedEdge(hub.Box.Rect, laid.Rect) is not null
                        && !boxes.Any(box => ShapeRelation.Of(box.Rect, laid.Rect).Overlaps)
                        && !Goals(boxes).Any(box => ShapeRelation.Of(box.Rect, laid.Rect).NearerThan(gap)))
                        seats.Add(laid);
                }
        }
        return seats.Count == 0 ? null : rng.Pick(seats);
    }

    private Box Laid(LaidHub hub, NeighbourRequest request, Side side, int seat) =>
        request.Box(RectLayout.Lay(hub.Box.Rect, new EdgeSpan(side, new Span(seat, seat + request.Size.Along)), request.Size.Depth), envelope);

    private int? Draw(IReadOnlyList<Span> ground, IReadOnlyList<Span> kept, int along)
    {
        var free = Free(ground, kept, along, gap);
        if (free.Count == 0) return null;
        var chosen = rng.Pick(free);
        return chosen.Min + rng.NextInt(0, chosen.Length - along + 1);
    }

    private static IEnumerable<Box> Goals(IEnumerable<Box> boxes) => boxes.Where(box => box.Role is TeamRoles.Spawn or TeamRoles.Wool);

    /// <summary>The stretches of <paramref name="ground"/> with room for <paramref name="along"/> cells that stay <paramref name="gap"/> cells off each of <paramref name="kept"/>.</summary>
    public static IReadOnlyList<Span> Free(IReadOnlyList<Span> ground, IReadOnlyList<Span> kept, int along, int gap)
    {
        var free = new List<Span>();
        foreach (var run in ground)
        {
            var from = run.Min;
            foreach (var box in kept.Where(box => box.Shared(run) > -gap).OrderBy(box => box.Min))
            {
                Add(from, box.Min - gap);
                from = Math.Max(from, box.Max + gap);
            }
            Add(from, run.Max);
        }
        return free;

        void Add(int from, int to)
        {
            if (to - from >= along) free.Add(new(from, to));
        }
    }

    /// <summary><paramref name="ground"/> cut to where a side <paramref name="along"/> cells long has its middle within <paramref name="slack"/> cells of <paramref name="middle"/>.</summary>
    public static IReadOnlyList<Span> Near(IReadOnlyList<Span> ground, int along, double middle, int slack)
    {
        var low = (int)Math.Ceiling(middle - along / 2.0 - slack);
        var high = (int)Math.Floor(middle - along / 2.0 + slack) + along;
        return [.. ground.Select(run => new Span(Math.Max(run.Min, low), Math.Min(run.Max, high))).Where(run => !run.IsEmpty)];
    }

    /// <summary>The stretch of <paramref name="side"/> that <paramref name="seated"/> takes from a box <paramref name="depth"/> cells deep, or null where it lies further out.</summary>
    public static Span? KeptClear(ColumnRect hub, Side side, int depth, ColumnRect seated, int gap)
    {
        var onSide = Frame.OfSide(hub, side).ToLocal(seated);
        return onSide.Z.Shared(new Span(0, depth)) > -gap ? onSide.X : null;
    }
}
