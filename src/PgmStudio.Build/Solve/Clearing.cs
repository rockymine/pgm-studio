using PgmStudio.Geom;

namespace PgmStudio.Build.Solve;

/// <summary>Arms taken off a ground: the raised ones cut away, then the sunk ones filled.</summary>
public static class Clearing
{
    /// <summary>The narrow arms cleared; an arm that may not move still counts as ground.</summary>
    public static Dictionary<Column, int> OfNarrowArms(IReadOnlyDictionary<Column, int> tops, Func<Column, bool> movable)
    {
        var cleared = new Dictionary<Column, int>(tops);
        foreach (var (cell, top) in NarrowArms.Raised(tops)) cleared[cell] = top;
        foreach (var (cell, top) in NarrowArms.Sunk(cleared)) cleared[cell] = top;
        return cleared.Where(column => column.Value != tops[column.Key] && movable(column.Key))
            .ToDictionary(column => column.Key, column => column.Value);
    }
}
