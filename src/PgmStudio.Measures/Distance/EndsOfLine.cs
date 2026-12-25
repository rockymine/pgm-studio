using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>The end of a road and the nearest place.</summary>
/// <param name="End">The paved column nearest to the place.</param>
/// <param name="Gap">The blocks between the two side to side, null without a place.</param>
/// <param name="At">The nearest column of the place.</param>
/// <param name="Place">The place in words.</param>
public readonly record struct EndOfLine(Column End, int? Gap, Column At, string Place);

/// <summary>Reads how the paving at both ends of a road meets a place a road may end at.</summary>
public static class EndsOfLine
{
    /// <summary>What an end may lie at besides a piece, in words.</summary>
    public const string Unnamed = "a cave mouth, another road or the void in a build region";

    private const string TheVoid = "the void in a build region";

    /// <summary>Each end of the paving of <paramref name="road"/> with the nearest place, or null without a line or paving.</summary>
    public static IReadOnlyList<EndOfLine>? Of(Space space, Subject road, Other other)
    {
        if (space is not { World: not null, Surface: { } surface } || Readings.Line(space, road) is not { Count: > 0 } line) return null;
        var paved = road.BlocksIn(space.Record).Keys.ToHashSet();
        if (paved.Count == 0) return null;
        var pieces = space.Once($"{nameof(EndsOfLine)} {other}", () => Pieces(space, surface.Keys, other));
        var open = space.Once(nameof(EndsOfLine), () => Open(space, surface));
        var roads = Readings.Paths(space).Where(path => path != road.Piece)
            .SelectMany(path => new Subject(path).BlocksIn(space.Record).Keys.Select(cell => (At: cell, Place: path.Stated))).ToList();
        var places = pieces.Concat(roads).Concat(open).ToLookup(place => place.Place, place => place.At);
        return [.. new[] { Paving(line, paved), Paving([.. line.Reverse()], paved) }.Select(end =>
            places.Select(place => Meeting(end, [.. place], place.Key))
                .DefaultIfEmpty(new EndOfLine(end.Cells[0], null, end.Cells[0], ""))
                .MinBy(place => place.Gap)).Distinct()];
    }

    private static (List<Column> Cells, int HalfWidth) Paving(IReadOnlyList<Column> line, HashSet<Column> paved)
    {
        var stations = paved.ToLookup(cell => line.MinBy(station => station.DistanceTo(cell)));
        var last = line.First(station => stations[station].Any());
        var width = stations.Max(station => station.Max(cell => cell.StepsTo(station.Key)));
        return ([.. last.Within(width).Cells().Select(cell => new Column(cell.X, cell.Z)).Where(paved.Contains)], width + 1);
    }

    private static EndOfLine Meeting((List<Column> Cells, int HalfWidth) end, IReadOnlyList<Column> place, string name)
    {
        var meeting = Math.Min(Math.Min(end.HalfWidth, place.Count), end.Cells.Count);
        return end.Cells.Select(cell =>
            {
                var at = place.MinBy(other => cell.SideStepsTo(other));
                return new EndOfLine(cell, Math.Max(0, cell.SideStepsTo(at) - (name == TheVoid ? 0 : 1)), at, name);
            })
            .OrderBy(cell => cell.Gap).ElementAt(meeting - 1);
    }

    private static List<(Column At, string Place)> Pieces(Space space, IEnumerable<Column> ground, Other other) =>
        [.. from cell in ground.Order()
            from held in space.Record.StackAt(cell.X, cell.Z)
            let piece = space.Record.WholePieceOf(held.Piece)
            where other.Names(space.Record, piece, held.Part)
            select (cell, piece.Stated),
            .. from room in StatedRoom.All(space)
               where other.Names(space.Record, room.Piece) && space.Record.IsOpenRoom(room.Piece)
               from cell in room.Columns
               select (cell, room.Piece.Stated)];

    private static List<(Column At, string Place)> Open(Space space, IReadOnlyDictionary<Column, int> surface)
    {
        var zone = space.Zones.OverVoid ? BuildZones.Stated(space).SelectMany(piece => piece).ToHashSet() : null;
        var carved = space.Record.Steps.Where(step => step.Stage == BuildStages.Caves).ToList();
        return [.. surface.OrderBy(column => column.Key).SelectMany(column => Of(column.Key, column.Value).Select(place => (column.Key, place)))];

        IEnumerable<string> Of(Column cell, int top)
        {
            if (carved.Any(step => step.CoursesAt(cell) is { IsEmpty: false } wrote && wrote.Highest >= top - 1)) yield return "a cave mouth";
            if (Extent.Rim(space, cell) && (zone is null || cell.Beside().Any(zone.Contains))) yield return TheVoid;
        }
    }
}
