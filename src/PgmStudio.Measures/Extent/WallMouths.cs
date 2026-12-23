using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

/// <summary>How wide the ground is that an approach wall closes, before anything is built.</summary>
public static class WallMouths
{
    /// <summary>Each stated wall, images left out, with the ground on both its faces, or null without a board reading.</summary>
    public static IReadOnlyList<(WallStructure Wall, int Blocks, Columns Band)>? Of(Space space)
    {
        if (RegionCount.Of(space, BoardRegions.Island) is not { } islands) return null;
        var land = islands.Aggregate(Columns.Empty, (all, island) => all.Union(island.Columns));
        return
        [
            .. (space.Standing?.Intent.Structures?.Walls ?? []).Where(wall => string.IsNullOrEmpty(wall.Stamp.Kind) || wall.Stamp.Image == 0)
                .Where(wall => wall.Start != wall.End).Select(wall => Mouth(wall, land)),
        ];
    }

    private static (WallStructure, int, Columns) Mouth(WallStructure wall, Columns land)
    {
        double[][] ends = [[wall.Start.X, wall.Start.Z], [wall.End.X, wall.End.Z]];
        var band = Columns.Of(Shape.Line(ends, WallStructure.Thickness / 2.0).Cells().Select(cell => (Column)cell));
        var alongX = Math.Abs(wall.End.X - wall.Start.X) >= Math.Abs(wall.End.Z - wall.Start.Z);
        var rows = band.GroupBy(column => alongX ? column.X : column.Z).ToList();
        var closed = rows.Where(row => row.All(land.Contains)).ToList();
        return (wall, (int)Math.Round(closed.Count * Polyline.Length(ends) / rows.Count), Columns.Of(closed.SelectMany(row => row)));
    }
}
