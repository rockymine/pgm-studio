using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>One place a way may start or end at.</summary>
/// <param name="Name">What it is called in an answer.</param>
/// <param name="Start">Where a way leaving it starts.</param>
/// <param name="Ends">Where a way to it may end.</param>
/// <param name="Reached">Whether a way only has to reach it.</param>
public sealed record WayStop(string Name, WalkPlace Start, IReadOnlyList<WalkPlace> Ends, bool Reached = false)
{
    /// <summary>A place gone to by coordinate or id.</summary>
    public static WayStop At(string name, WalkPlace place) => new(name, place, [place]);

    /// <summary>The stops a word names, or none where the map has no such place.</summary>
    /// <param name="space">The built map.</param>
    /// <param name="word">A word of <see cref="Seated.Words"/>.</param>
    /// <param name="whose">Whose, or null for any team's.</param>
    /// <param name="team">The team that asks, which <paramref name="whose"/> is told from.</param>
    public static IReadOnlyList<WayStop> Named(Space space, string word, Whose? whose, string? team) =>
    [
        .. from place in Seated.All(space)
           where place.Answers(word) && (whose is null || (place.Team.Length > 0 && place.Of(team!) == (whose == Whose.Own)))
           select Of(space, $"{word} {place.Id}", place, team),
    ];

    /// <summary>A place as a stop for <paramref name="team"/>; its own closed place ends at the edge.</summary>
    public static WayStop Of(Space space, string name, Seated place, string? team)
    {
        var stop = new WayStop(name, place.Seat, place.Ends(space), place.Reached is not null);
        if (team is not { Length: > 0 } || !string.Equals(place.Team, team, StringComparison.OrdinalIgnoreCase)) return stop;
        var ground = TeamWays.Ground(space, team);
        if (stop.Ends.Any(ground.Passable.Contains)) return stop;
        var round = TeamWays.Round(space, team, place.Seat);
        var edge = ground.Ground.Where(at => ground.Passable.Contains(at) && round.Any(area => area.Contains(at.X, at.Z))).ToList();
        if (edge.Count == 0) return stop;
        var storey = edge.Min(at => Math.Abs(at.Y - place.Seat.Y)) + Player.Step;
        edge = [.. edge.Where(at => Math.Abs(at.Y - place.Seat.Y) <= storey)];
        return stop with { Start = edge.MinBy(at => at.Cell.StepsTo(place.Seat.Cell)), Ends = edge };
    }
}

/// <summary>A narrow place on a way.</summary>
/// <param name="At">Where it is.</param>
/// <param name="Width">How wide the way is there.</param>
/// <param name="Piece">The piece nearest beside it, or null.</param>
public sealed record WayNarrow(WalkPlace At, int Width, PieceId? Piece)
{
    /// <summary>Which piece other than the ground holds a block nearest <paramref name="at"/> in the room a way asks, or null.</summary>
    /// <param name="space">The built map.</param>
    /// <param name="at">Where the way is narrow.</param>
    /// <param name="reach">How far round it to look.</param>
    /// <param name="high">The open blocks asked over each place.</param>
    public static PieceId? Beside(Space space, WalkPlace at, int reach, int high) =>
        space.World is not { } world ? null
        : at.Cell.Within(reach).CellsAlongZ().OrderBy(near => near.StepsTo(at.Cell))
            .SelectMany(near => Enumerable.Range(at.Y, high)
                .Where(course => BlockRead.Of(world, near.X, course, near.Z).InTheWay)
                .Select(course => space.Record.BlockAt(near.X, course, near.Z) is { } held ? (PieceId?)space.Record.WholePieceOf(held.Piece) : null))
            .FirstOrDefault(piece => piece is { } one && !Seated.IsGround(one));
}

/// <summary>The way found between two places.</summary>
/// <param name="Path">The way walked.</param>
/// <param name="From">What it starts at.</param>
/// <param name="To">What it ends at.</param>
/// <param name="Found">How wide it is.</param>
/// <param name="MostAtOnce">The most blocks placed at one place.</param>
/// <param name="Bridged">The blocks laid over the void.</param>
/// <param name="Narrowest">Where it is narrower than asked, or null.</param>
public sealed record WayFound(WalkPath Path, WayStop From, WayStop To, int Found, int MostAtOnce, int Bridged, WayNarrow? Narrowest)
{
    /// <summary>The blocks of <paramref name="seals"/> a player breaks to walk the way, a gap one wide and a player high.</summary>
    public int Broken(IReadOnlySet<BlockPlace> seals) =>
        Path.Places.SelectMany(place => Enumerable.Range(place.Y, Player.Height).Select(course => new BlockPlace(place.X, course, place.Z)))
            .Where(seals.Contains).Distinct().Count();

    /// <summary>The way from one of <paramref name="froms"/> past each of <paramref name="via"/> to one of <paramref name="tos"/>.</summary>
    /// <param name="space">The built map.</param>
    /// <param name="ground">The ground open to who walks it.</param>
    /// <param name="froms">Where it may start.</param>
    /// <param name="via">What it passes, in order.</param>
    /// <param name="tos">Where it may end.</param>
    /// <param name="wide">The blocks across asked.</param>
    /// <param name="high">The open blocks asked over it.</param>
    /// <param name="aim">What orders the ways.</param>
    /// <returns>The widest way up to what is asked, or null.</returns>
    public static WayFound? Between(Space space, WalkGround ground, IReadOnlyList<WayStop> froms, IReadOnlyList<IReadOnlyList<WayStop>> via,
        IReadOnlyList<WayStop> tos, int wide, int high, WalkAim aim)
    {
        var ends = froms.SelectMany(stop => stop.Ends.Prepend(stop.Start)).Concat(tos.SelectMany(stop => stop.Ends)).Distinct().ToList();
        for (var across = wide; across >= 1; across--)
        {
            var narrowed = WalkWidth.Narrowed(ground, across, high, ends);
            if (Along(narrowed, froms, [.. via, tos], aim) is not var (path, from, to)) continue;
            var most = Walk.Climbed(path.Places, narrowed).Where((_, index) => narrowed.Ground.Contains(path.Places[index])).DefaultIfEmpty(0).Max();
            var bridged = path.Places.Count(place => ground.Bridgeable.Contains(place) && !ground.Ground.Contains(place));
            return new WayFound(path, from, to, across, most, bridged, across < wide ? NarrowestOn(space, ground, path, ends, wide, high) : null);
        }
        return null;
    }

    internal static (WalkPath Path, WayStop From, WayStop To)? Along(WalkGround ground, IReadOnlyList<WayStop> froms,
        IReadOnlyList<IReadOnlyList<WayStop>> legs, WalkAim aim)
    {
        (WalkPath Path, WayStop From, WayStop To)? best = null;
        foreach (var from in froms)
        {
            var at = from.Start;
            var places = new List<WalkPlace> { at };
            var cost = new WalkCost();
            WayStop? last = null;
            foreach (var leg in legs)
            {
                last = null;
                if (!ground.Passable.Contains(at)) break;
                var field = Walk.Field(at, ground, aim == WalkAim.Comfort ? WalkAim.Travel : aim);
                var found = (from stop in leg
                             from end in stop.Ends
                             where field.ContainsKey(end)
                             orderby Rank(field[end], aim).First, Rank(field[end], aim).Then
                             select (Stop: stop, End: end)).FirstOrDefault();
                if (found.Stop is null) break;
                var path = Walk.Between(at, found.End, ground, aim)!;
                places.AddRange(path.Places.Skip(1));
                cost = new WalkCost(cost.Distance + path.Cost.Distance, cost.Blocks + path.Cost.Blocks, cost.Falls + path.Cost.Falls,
                    Math.Max(cost.GreatestFall, path.Cost.GreatestFall));
                (at, last) = (found.End, found.Stop);
            }
            if (last is null) continue;
            var whole = new WalkPath(places, cost);
            if (best is null || Rank(whole.Cost, aim).CompareTo(Rank(best.Value.Path.Cost, aim)) < 0) best = (whole, from, last);
        }
        return best;
    }

    private static (int First, int Then) Rank(WalkCost cost, WalkAim aim) =>
        aim == WalkAim.Reach ? (cost.Blocks, cost.Distance) : (cost.Distance, cost.Blocks);

    internal static WayNarrow? NarrowestOn(Space space, WalkGround ground, WalkPath path, IReadOnlyList<WalkPlace> ends, int wide, int high)
    {
        var free = Enumerable.Range(2, wide - 1).Select(across => (across, places: WalkWidth.Free(ground, across, high))).ToList();
        var open = Walk.Field(path.Places[0], WalkWidth.Narrowed(ground, wide, high, ends));
        var reached = path.Places.Count - 1;
        while (reached > 0 && !open.ContainsKey(path.Places[reached])) reached--;
        var narrowest = (from place in path.Places.Skip(reached + 1).Concat(path.Places.Take(reached + 1))
                         where !ends.Any(end => end.Cell.StepsTo(place.Cell) <= WalkWidth.Allowed)
                         let width = free.Where(row => row.places.Contains(place)).Select(row => row.across).DefaultIfEmpty(1).Max()
                         where width < wide
                         orderby width
                         select (Place: (WalkPlace?)place, Width: width)).FirstOrDefault();
        return narrowest.Place is { } at ? new WayNarrow(at, narrowest.Width, WayNarrow.Beside(space, at, wide, high)) : null;
    }
}
