using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

/// <summary>One shortest walk over the board.</summary>
/// <param name="From">What it leads from.</param>
/// <param name="Blocks">Its length.</param>
/// <param name="End">The column it ends at.</param>
public sealed record BoardWay(Seated From, int Blocks, (int X, int Z) End);

/// <summary>The shortest walks from the stated spawns and wools of a board.</summary>
public static class BoardWays
{
    /// <summary>The walk from each authored <paramref name="word"/> to its team's nearest <paramref name="to"/>, or null where the board has none.</summary>
    /// <param name="to">The crossing, walked to the zone past it, or a stated thing.</param>
    public static IReadOnlyList<BoardWay>? To(Space space, string word, string to)
    {
        if (to != BoardRegions.Crossing)
            return space.Board is null ? null : Nearest(space, word, to, thing => Seated.All(space).Where(other => other.Word == to && other.Of(thing.Team))
                .Select(other => ((int, int))((Column)other.Seat.Cell).FirstBlock(space.Ground!.BlocksPerCell)));
        return RegionCount.Of(space, to) is not { Count: > 0 } crossings ? null
            : Nearest(space, word, to, thing => crossings.Where(crossing => crossing.Team is null || thing.Of(crossing.Team))
                .SelectMany(crossing => crossing.Edges).Select(edge => ((int, int))edge.Outside));
    }

    private static IReadOnlyList<BoardWay>? Nearest(Space space, string word, string to, Func<Seated, IEnumerable<(int X, int Z)>> ends) =>
        space.Ground is not { } ground ? null : space.Once($"{nameof(BoardWays)} {word} {to}", () => (IReadOnlyList<BoardWay>)
        [
            .. from thing in Seated.All(space)
               where thing.Word == word && thing.Image == 0
               let past = ends(thing).GroupBy(column => ((int, int))Column.CellHolding(column.X, column.Z, ground.BlocksPerCell)).ToDictionary(cell => cell.Key, cell => cell.First())
               let way = Walk.Field(thing.Seat, ground).Where(reached => past.ContainsKey(reached.Key.Cell)).OrderBy(reached => reached.Value.Distance)
                   .Select(reached => new BoardWay(thing, reached.Value.Distance, past[reached.Key.Cell])).FirstOrDefault()
               where way is not null
               select way,
        ]);
}
