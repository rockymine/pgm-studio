using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>The void beside the floor of an enclosure.</summary>
public static class EnclosureVoids
{
    /// <summary>The columns of that void and the lowest block in each closed one, or null where none is known.</summary>
    /// <param name="space">What may be read.</param>
    /// <param name="enclosure">The enclosure asked.</param>
    public static (Columns Void, IReadOnlyList<(int X, int Y, int Z)> Closed)? Of(Space space, Subject enclosure)
    {
        if (space is not { World: { } world, Regions: { } regions } || !regions.TryGetValue(PlayRegions.EnclosureVoid, out var every)) return null;
        var own = enclosure.BlocksIn(space.Record);
        if (own.Count == 0) return null;
        var under = Columns.Of(own.Keys.Select(cell => (Column)cell));
        var open = Columns.Of(every.Components().Where(piece => piece.Overlaps(under)).SelectMany(piece => piece));
        var roof = own.Values.Max(courses => courses.Highest);
        return (open,
        [
            .. open.Select(cell => (Cell: cell, Roof: RoofOver(space.Record, cell, own.GetValueOrDefault(cell), roof)))
                .Select(column => Enumerable.Range(0, column.Roof).Where(y => world.GetBlock(column.Cell.X, y, column.Cell.Z).Id != Blocks.Air)
                    .Select(y => ((int X, int Y, int Z)?)(column.Cell.X, y, column.Cell.Z)).FirstOrDefault())
                .OfType<(int X, int Y, int Z)>(),
        ]);
    }

    private static int RoofOver(WorldProvenance record, Column cell, CourseSet own, int roof) =>
        record.StackAt(cell.X, cell.Z).Where(held => held.Part == StampParts.Roof).Select(held => held.Courses.Lowest)
            .Append(own.IsEmpty ? roof : own.Lowest).Min();
}
