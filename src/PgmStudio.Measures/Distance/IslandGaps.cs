using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

/// <summary>The void between two islands that one build zone joins.</summary>
/// <param name="From">One island.</param>
/// <param name="To">The other island.</param>
/// <param name="Blocks">The straight distance over the void between them.</param>
/// <param name="Over">The columns between their nearest places.</param>
/// <param name="Teams">Whether only the sides of two teams touch the zone.</param>
public sealed record IslandGap(BoardRegion From, BoardRegion To, int Blocks, Columns Over, bool Teams);

/// <summary>Reads the gaps between the islands of the board reading.</summary>
public static class IslandGaps
{
    private const double HalfWidth = 0.7;

    /// <summary>Every gap a player builds straight across, images of an earlier one left out, or null without a board reading.</summary>
    public static IReadOnlyList<IslandGap>? Of(Space space) =>
        RegionCount.Of(space, BoardRegions.Island) is { } islands ? space.Once(nameof(IslandGaps), () => Read(space, islands)) : null;

    private static IReadOnlyList<IslandGap> Read(Space space, IReadOnlyList<BoardRegion> islands)
    {
        var gaps = new Dictionary<(int, int), IslandGap>();
        foreach (var zone in Columns.Of(space.Zones.Zone.Select(cell => (Column)cell)).Components())
        {
            var beside = zone.Grown(1, Neighbours.Four);
            var touching = islands.Select(island => (Island: island, Shore: island.Columns.Intersect(beside))).Where(side => !side.Shore.IsEmpty).ToList();
            foreach (var (from, index) in touching.Select((side, index) => (side, index)))
                foreach (var to in touching.Skip(index + 1))
                {
                    if (gaps.ContainsKey((from.Island.Number, to.Island.Number))) continue;
                    var (one, two) = ShapeRelation.NearestPair(from.Shore, to.Shore)!.Value;
                    var over = Columns.Of(Shape.Line([one, two], HalfWidth).Cells().Select(cell => (Column)cell)).Except(from.Island.Columns).Except(to.Island.Columns);
                    var teams = from.Island.Team is { } team && to.Island.Team is { } other && team != other;
                    if (!teams && Side(space, from.Island) != Side(space, to.Island)) continue;
                    if (ShapeRelation.Of(from.Shore, to.Shore).Touches || (teams ? touching.Count > 2 : !over.Except(zone).IsEmpty || touching.Any(side => side.Island.Columns.Overlaps(over)))) continue;
                    gaps[(from.Island.Number, to.Island.Number)] = new IslandGap(from.Island, to.Island,
                        (int)Math.Round(ShapeRelation.Of(teams ? from.Island.Columns : from.Shore, teams ? to.Island.Columns : to.Shore).Distance), over, teams);
                }
        }
        return [.. gaps.GroupBy(gap => First(space, islands, gap.Key)).OrderBy(images => images.Key).Select(images => images.First().Value)];
    }

    private static string? Side(Space space, BoardRegion island) => island.Team
        ?? space.Stated.Spawns.MinBy(spawn => island.Columns.Middle.DistanceTo(Column.Holding(spawn.Point.X, spawn.Point.Z)))?.Team;

    private static (int, int) First(Space space, IReadOnlyList<BoardRegion> islands, (int From, int To) pair)
    {
        int Image(int number, int step)
        {
            var columns = islands.First(island => island.Number == number).Columns;
            return islands.FirstOrDefault(island => space.Mirror!.Carries(columns, island.Columns, step))?.Number ?? number;
        }
        return Enumerable.Range(0, space.Mirror?.Order ?? 1)
            .Select(step => step == 0 ? (One: pair.From, Two: pair.To) : (One: Image(pair.From, step), Two: Image(pair.To, step)))
            .Select(image => image.One <= image.Two ? image : (One: image.Two, Two: image.One)).Min();
    }
}
