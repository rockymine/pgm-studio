using PgmStudio.Geom;

namespace PgmStudio.Build.Reading;

/// <summary>The lanes to a wool room: the land from the first narrow place on the way to it that leads nowhere else.</summary>
public static class WoolLane
{
    /// <summary>The longest cut a lane begins at, in blocks.</summary>
    public const int Widest = 30;

    /// <summary>How far on along the way no cut may be shorter than the one a lane begins at, in blocks.</summary>
    public const int Ahead = 16;

    /// <summary>How near the room no lane begins, in blocks.</summary>
    public const int Door = 5;

    /// <summary>How near the room no lane begins, as a share of the length of the cut.</summary>
    public const double DoorShare = 0.7;

    /// <summary>How much longer than the shortest a cut may be and still count as the narrow place.</summary>
    public const double Same = 1.1;

    /// <summary>How many times the shortest cut on the whole way a lane may begin at.</summary>
    public const double Wider = 2;

    private const double Close = 0.5;

    /// <summary>The fewest blocks of a hole a room stands in a clamp round.</summary>
    public const int Hole = 9;

    /// <summary>The lanes to <paramref name="room"/>: one, two where it stands between the ends of two, or none.</summary>
    /// <param name="island">The land the room stands on, the room included.</param>
    /// <param name="room">The columns of the room.</param>
    /// <param name="fronts">Where players come onto the land.</param>
    /// <param name="others">The spawns and the other wool rooms.</param>
    /// <param name="cell">How many blocks a column of the board stands for.</param>
    public static IReadOnlyList<Columns> Of(Columns island, Columns room, Columns fronts, Columns others, int cell = 1)
    {
        var filled = island.Filled();
        var elsewhere = others.Intersect(filled);
        if (elsewhere.IsEmpty && filled.Squares(Widest / cell + 1).IsEmpty) return [island.Except(room)];
        var way = Cells.ShortestWay(fronts, room, island).Where(column => !room.Contains(column)).ToList();
        if (way.Count == 0) return [];
        if (!elsewhere.IsEmpty) elsewhere = elsewhere.Union(fronts);

        if (Begin(way, filled, room, elsewhere, cell) is { } cut)
            return [Behind(filled, room, cut).Intersect(island)];
        if (Clamp(island, filled, room, elsewhere, cell) is not var (one, two)) return [];
        var both = Behind(island, room, one, two);
        Columns[] arms = [Nearer(both, one, two), Nearer(both, two, one)];
        return arms.All(arm => arm.Overlaps(room.Grown(1))) ? arms : [both];
    }

    private static StraightCut? Begin(IReadOnlyList<Column> way, Columns filled, Columns room, Columns elsewhere, int cell)
    {
        var cuts = way.Select((column, place) => StraightCut.Through(column, filled, (Widest + 10.0) / cell).FirstOrDefault(cut => Closes(cut.Columns, filled, room, elsewhere)) is { } cut
            && way.Count - place >= Math.Max((double)Door / cell, DoorShare * cut.Length) ? cut : null).ToList();
        if (cuts.Min(cut => cut?.Length) is not { } shortest) return null;
        for (var place = 0; place < cuts.Count; place++)
        {
            if (cuts[place] is not { } cut || cut.Length > Math.Min((double)Widest / cell, Wider * shortest)) continue;
            var next = cuts.Skip(place).Take(Math.Max(1, Ahead / cell)).OfType<StraightCut>().ToList();
            var least = next.Min(other => other.Length);
            if (cut.Length <= Same * least) return next.First(other => other.Length <= least + Close);
        }
        return null;
    }

    private static (StraightCut One, StraightCut Two)? Clamp(Columns island, Columns filled, Columns room, Columns elsewhere, int cell)
    {
        if (filled.Except(island).Components().Where(hole => hole.Count * cell * cell >= Hole)
                .MinBy(hole => ShapeRelation.Of(hole, room).Distance) is not { } hole) return null;
        var middle = hole.Middle;
        double Bearing(Column column) => Heading.YawTo(middle.X, middle.Z, column.X, column.Z);
        var cuts = hole.Grown(1).Intersect(island)
            .Select(column => (Bearing: Bearing(column), Cut: StraightCut.Through(column, island, (double)Widest / cell)
                .FirstOrDefault(cut => hole.Contains(cut.From) != hole.Contains(cut.To) && !cut.Columns.Overlaps(room))))
            .Where(from => from.Cut is not null).ToList();
        var pairs = cuts.SelectMany((one, at) => cuts.Skip(at + 1).Where(two => Math.Abs(Heading.Wrap(one.Bearing - two.Bearing)) > 60)
            .Select(two => (One: one.Cut!, Two: two.Cut!, Length: one.Cut!.Length + two.Cut!.Length))).OrderBy(pair => pair.Length);

        (StraightCut, StraightCut)? chosen = null;
        var (least, most) = (double.PositiveInfinity, 0);
        foreach (var pair in pairs)
        {
            if (pair.Length > Same * least + 2 * Close) break;
            var both = pair.One.Columns.Union(pair.Two.Columns);
            if (!Closes(both, island, room, elsewhere)) continue;
            least = Math.Min(least, pair.Length);
            if (Behind(island, room, pair.One, pair.Two).Count is var land && land <= most) continue;
            (chosen, most) = ((pair.One, pair.Two), land);
        }
        return chosen;
    }

    private static bool Closes(Columns cut, Columns land, Columns room, Columns elsewhere) =>
        !cut.Overlaps(room) && !cut.Overlaps(elsewhere) && !land.Joins(room, elsewhere, cut);

    private static Columns Behind(Columns land, Columns room, params StraightCut[] cuts)
    {
        var line = Columns.Of(cuts.SelectMany(cut => cut.Columns));
        return land.Except(line).Reached(room).Union(line).Except(room);
    }

    private static Columns Nearer(Columns land, StraightCut cut, StraightCut other) =>
        Columns.Where(land.Bounds, column => land.Contains(column) && cut.Columns.DistanceTo(column) <= other.Columns.DistanceTo(column)).Reached(cut.Columns);
}
