using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>How much of a road's stated width is left at one station of its line.</summary>
/// <param name="Drawn">The columns the road states across its line there.</param>
/// <param name="Taken">The blocks of them on which nobody walks.</param>
/// <param name="By">The piece standing on most of those.</param>
public readonly record struct RoadWidth(int Drawn, IReadOnlyList<BlockPlace> Taken, PieceId By)
{
    /// <summary>The columns left over the columns stated.</summary>
    public double Left => (Drawn - Taken.Count) / (double)Drawn;
}

/// <summary>Reads across the line of a road how many of its stated columns are left to walk on.</summary>
public static class RoadWidths
{
    /// <summary>Every station at which a piece stands on the road, or null without a world or its line.</summary>
    /// <param name="other">The pieces that count as standing on it.</param>
    public static IReadOnlyList<RoadWidth>? Of(Space space, StatedPiece road, Other other)
    {
        if (space.World is null || road.Blocks.Count == 0 || space.Record.Listed(road.Piece)?.Shape?.Centreline() is not { Count: > 0 } line) return null;
        var drawn = road.Blocks.GroupBy(block => new Column(block.X, block.Z)).ToDictionary(cell => cell.Key, cell => cell.Max(block => block.Y));
        var walked = HeightDifference.StandingAlong(space, new Subject(road.Piece), line);
        var on = drawn.Select(cell => (cell.Key, By: Standing(space, cell.Key, (HeightDifference.OnABridge(space, cell.Key, cell.Value + 1, walked[line.Index().MinBy(station => station.Item.StepsTo(cell.Key)).Index]) ?? cell.Value + 1) - 1, other)))
            .Where(cell => cell.By is not null).ToDictionary(cell => cell.Key, cell => cell.By!.Value);
        if (on.Count == 0) return [];
        var reach = drawn.Keys.Max(cell => line.Min(station => station.StepsTo(cell)));
        var (first, last) = (Docked(line), line.Count - Docked([.. line.Reverse()]));
        return [.. Enumerable.Range(0, line.Count).Select(At).OfType<RoadWidth>()];

        RoadWidth? At(int station)
        {
            if (HeightDifference.Aside(line, station) is not { } aside) return null;
            var (here, docks) = (line[station].At(0), station < first || station >= last);
            var across = Enumerable.Range(-reach, 2 * reach + 1).Select(step => here + aside * step).Select(at => Column.Holding(at.X, at.Z))
                .Distinct().Where(drawn.ContainsKey).ToList();
            var taken = across.Where(cell => on.ContainsKey(cell) && !(docks && InAHouse(cell, drawn[cell]))).ToList();
            return taken.Count == 0 ? null
                : new(across.Count, [.. taken.Select(cell => new BlockPlace(cell.X, drawn[cell], cell.Z))], taken.GroupBy(cell => on[cell]).MaxBy(by => by.Count())!.Key);
        }

        int Docked(IReadOnlyList<Column> from)
        {
            if (from.Where(drawn.ContainsKey).Select(cell => (Column?)cell).FirstOrDefault() is not { } end
                || !end.Within(reach + 1).Cells().Any(cell => InAHouse(new Column(cell.X, cell.Z), drawn[end]))) return 0;
            var width = 2 * reach + 1;
            var outside = from.Take(width).TakeWhile(cell => !Inside(cell)).Count();
            var inside = outside == Math.Min(width, from.Count) ? 0 : outside + from.Skip(outside).TakeWhile(Inside).Count();
            return Math.Min(from.Count, inside + width);
        }

        bool Inside(Column cell) => drawn.TryGetValue(cell, out var height) && InAHouse(cell, height);

        bool InAHouse(Column cell, int height) => space.Record.StackAt(cell.X, cell.Z)
            .Any(held => StampParts.Within(held.Part, StampParts.House) && InTheWay(held, height));
    }

    private static bool InTheWay(ColumnPiece held, int road) =>
        !held.Courses.Intersect(CourseSet.Span(road, road + Step.MaxWalk + Walk.Headroom)).IsEmpty;

    private static PieceId? Standing(Space space, Column cell, int road, Other other)
    {
        if (Enumerable.Range(road, Step.MaxWalk + 1).Any(Walked)) return null;
        return space.Record.StackAt(cell.X, cell.Z)
            .Where(held => InTheWay(held, road))
            .Select(held => (Piece: space.Record.WholePieceOf(held.Piece), held.Part)).Where(held => other.Names(space.Record, held.Piece, held.Part))
            .Select(held => (PieceId?)held.Piece).LastOrDefault();

        bool Walked(int floor) => BlockRead.Of(space.World!, cell.X, floor, cell.Z).InTheWay
            && Cover.Above(space.World!, cell.X, floor, cell.Z, over => !over.InTheWay).Count >= Walk.Headroom;
    }
}
