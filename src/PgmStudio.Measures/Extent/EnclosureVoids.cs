using PgmStudio.Geom;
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
            .. open.Select(cell => (Cell: cell, Roof: Math.Min(Cover.Roof(space.Record, cell.X, -1, cell.Z, held => held.Part == StampParts.Roof)?.Course ?? int.MaxValue,
                    own.TryGetValue(cell, out var courses) ? courses.Lowest : roof)))
                .Select(column => Cover.FreeOver(world, column.Cell.X, -1, column.Cell.Z).Until is { } lowest && lowest.At.Y < column.Roof ? lowest.At : default((int X, int Y, int Z)?))
                .OfType<(int X, int Y, int Z)>(),
        ]);
    }
}
