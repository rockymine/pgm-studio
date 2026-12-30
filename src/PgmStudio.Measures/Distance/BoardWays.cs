using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

/// <summary>One shortest walk over the board.</summary>
/// <param name="From">What it leads from.</param>
/// <param name="Blocks">Its length.</param>
/// <param name="End">The column it ends at.</param>
public sealed record BoardWay(Seated From, int Blocks, Column End);

/// <summary>The shortest walks from the stated spawns and wools of a board.</summary>
public static class BoardWays
{
    /// <summary>The walk from each authored <paramref name="word"/> to its team's nearest <paramref name="to"/>, or null where the board has none.</summary>
    /// <param name="to">The crossing, walked to the zone past it, or a stated place.</param>
    public static IReadOnlyList<BoardWay>? To(Space space, string word, string to)
    {
        if (to != BoardRegions.Crossing)
            return space.Board is null ? null : Nearest(space, word, to, place => Seated.All(space).Where(other => other.Covers && other.Word == to && other.Of(place.Team))
                .Select(other => (Column)other.Seat.Cell.FirstBlock(space.Ground!.BlocksPerCell)));
        return RegionCount.Of(space, to) is not { Count: > 0 } crossings ? null
            : Nearest(space, word, to, place => crossings.Where(crossing => crossing.Team is null || place.Of(crossing.Team))
                .SelectMany(crossing => crossing.Edges).Select(edge => (Column)edge.Outside));
    }

    private static IReadOnlyList<BoardWay>? Nearest(Space space, string word, string to, Func<Seated, IEnumerable<Column>> ends) =>
        space.Ground is not { } ground ? null : space.Once($"{nameof(BoardWays)} {word} {to}", () => (IReadOnlyList<BoardWay>)
        [
            .. from place in Seated.All(space)
               where place.Covers && place.Word == word && place.Image == 0
               let past = ends(place).GroupBy(column => (Column)Column.CellHolding(column.X, column.Z, ground.BlocksPerCell)).ToDictionary(cell => cell.Key, cell => cell.First())
               let way = Walk.Field(place.Seat, ground).Where(reached => past.ContainsKey(reached.Key.Cell)).OrderBy(reached => reached.Value.Distance)
                   .Select(reached => new BoardWay(place, reached.Value.Distance, past[reached.Key.Cell])).FirstOrDefault()
               where way is not null
               select way,
        ]);
}
