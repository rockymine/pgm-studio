using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>The walks between the goals, spawns and wools of a map.</summary>
public static class Ways
{
    /// <summary>The width of each way the studio's rules ask.</summary>
    public static IEnumerable<Reading>? Widths(Space space, Subject subject, Other? against, int broken) =>
        WayQuestion.Studio.Widths(space, subject, against, broken);

    /// <summary>The most blocks placed at one place of each way the studio's rules ask.</summary>
    public static IEnumerable<Reading>? Climbs(Space space, Subject subject, Other? against, int broken) =>
        WayQuestion.Studio.Climbs(space, subject, against, broken);

    /// <summary>Everything placed that a player walks to from <paramref name="from"/>, nearest first, placing blocks where needed.</summary>
    public static IReadOnlyList<(Placed To, WalkCost Cost)> From(Space space, Placed from) =>
        space.Once($"{nameof(Ways)} {from.Subject}", () =>
        {
            var field = Walks.Field(from.Seat, space.Ground!, MeasureWay.FewestBlocksWalk);
            return (IReadOnlyList<(Placed To, WalkCost Cost)>)
            [
                .. space.Placed.Where(to => to.Subject.Piece != from.Subject.Piece && field.ContainsKey(to.Seat))
                    .Select(to => (to, field[to.Seat])).OrderBy(way => way.Item2.Distance),
            ];
        });

    /// <summary>The fewest blocks walk to the nearest <paramref name="word"/> of the same team, or of another, or null.</summary>
    public static (Placed To, WalkCost Cost)? Shortest(Space space, Placed from, string word, bool own) =>
        From(space, from).Where(way => way.To.Word == word && way.To.Beside(from) == own)
            .Cast<(Placed, WalkCost)?>().FirstOrDefault();

    /// <summary>The steepest climb of the careful walk to <paramref name="to"/> from the nearest of its team's own, or null.</summary>
    /// <param name="word">What the walk starts at.</param>
    public static (Placed From, WalkClimb Climb)? Steepest(Space space, Placed to, string word) =>
        Shortest(space, to, word, own: true) is { } home && Walks.Between(home.To.Seat, to.Seat, space.Ground!, MeasureWay.CarefulWalk) is { } way
            && WalkGrade.Steepest(way.Places, space.Ground!.BlocksPerCell) is { } climb ? (home.To, climb) : null;

    /// <summary>The fewest columns, corners counted, from a piece's bounds to a line laid as <paramref name="part"/>, or null.</summary>
    public static int? ToLine(Space space, PieceId piece, string part)
    {
        var lines = space.Once($"{nameof(ToLine)} {part}", () => (IReadOnlyList<Column>)
        [
            .. space.Record.PiecesLaying(part).SelectMany(laid => laid.Shape?.Centreline() ?? []).Select(cell => (Column)cell).Distinct(),
        ]);
        return lines.Count == 0 || Extent.Box(space.Record, piece) is not { } box ? null
            : lines.Min(cell => ShapeRelation.Of(ColumnRect.FromSize(cell.X, cell.Z, 1, 1), box.Footprint).Reach);
    }

    /// <summary>The nearest places outside every piece of kind <paramref name="room"/> walked to from <paramref name="seat"/> without placing a block.</summary>
    public static IReadOnlyList<WalkPlace> Out(Space space, WalkPlace seat, string room)
    {
        if (space.Ground is not { } ground) return [];
        var rooms = space.Once($"rooms {room}", () => Subject.Columns(space.Record, room));
        return space.Once($"{nameof(Out)} {room} {seat}", () =>
        {
            var outside = Walks.Field(seat, ground, MeasureWay.WalkOnFoot)
                .Where(reached => !rooms.Contains(reached.Key.Cell)).ToList();
            var nearest = outside.Select(reached => reached.Value.Distance).DefaultIfEmpty(0).Min();
            return outside.Where(reached => reached.Value.Distance <= nearest + 1).Select(reached => reached.Key).ToList();
        });
    }
}
