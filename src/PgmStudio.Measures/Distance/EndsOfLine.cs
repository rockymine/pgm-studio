using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>An end of a laid line and the nearest place it may lead to.</summary>
/// <param name="End">The last column of the line.</param>
/// <param name="Steps">The steps across the plan to the place, or null without one.</param>
/// <param name="At">The nearest column of the place.</param>
/// <param name="Place">The place in words.</param>
public readonly record struct EndOfLine(Column End, int? Steps, Column At, string Place);

/// <summary>Reads where the ends of a laid line lie: at a piece, a cave mouth, another line or the void.</summary>
public static class EndsOfLine
{
    /// <summary>What an end may lie at besides a piece, in words.</summary>
    public const string Unnamed = "a cave mouth, another road or the void";

    /// <summary>Each end of the line of <paramref name="road"/> with the nearest place, or null without a line.</summary>
    public static IReadOnlyList<EndOfLine>? Of(Space space, Subject road, Other other)
    {
        if (space is not { World: not null, Surface: { } surface } || Readings.Line(space, road) is not { } line) return null;
        var pieces = space.Once($"{nameof(EndsOfLine)} {other}", () => Pieces(space, surface.Keys, other));
        var open = space.Once(nameof(EndsOfLine), () => Open(space, surface));
        var roads = Readings.Paths(space).Where(path => path != road.Piece)
            .SelectMany(path => Readings.Line(space, path)!.Select(cell => (At: cell, Place: $"{path}"))).ToList();
        return [.. new[] { line[0], line[^1] }.Distinct().Select(end =>
            pieces.Concat(open).Concat(roads).Select(place => new EndOfLine(end, end.StepsTo(place.At), place.At, place.Place))
                .DefaultIfEmpty(new EndOfLine(end, null, end, ""))
                .MinBy(place => (place.Steps, end.DistanceTo(place.At))))];
    }

    private static List<(Column At, string Place)> Pieces(Space space, IEnumerable<Column> ground, Other other) =>
        [.. from cell in ground.Order()
            from held in space.Record.StackAt(cell.X, cell.Z)
            let piece = space.Record.WholePieceOf(held.Piece)
            where other.Names(piece, held.Part)
            select (cell, $"{piece}")];

    private static List<(Column At, string Place)> Open(Space space, IReadOnlyDictionary<Column, int> surface)
    {
        var carved = space.Record.Steps.Where(step => step.Stage == BuildStages.Caves).ToList();
        return [.. surface.OrderBy(column => column.Key).SelectMany(column => Of(column.Key, column.Value).Select(place => (column.Key, place)))];

        IEnumerable<string> Of(Column cell, int top)
        {
            if (carved.Any(step => step.CoursesAt(cell) is { IsEmpty: false } wrote && wrote.Highest >= top - 1)) yield return "a cave mouth";
            if (Extent.Rim(space, cell)) yield return "the void";
        }
    }
}
