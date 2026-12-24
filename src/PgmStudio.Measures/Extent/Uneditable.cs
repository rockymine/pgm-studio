using PgmStudio.Geom;
using PgmStudio.Intent;

namespace PgmStudio.Measures;

/// <summary>Ground over the void a player stands on that nobody may edit.</summary>
public static class Uneditable
{
    /// <summary>Its patches outside every closed area, largest first, or null where nobody builds or nothing was read.</summary>
    public static IReadOnlyList<Columns>? Patches(Space space)
    {
        if (space is not { Ground.Ground: { Count: > 0 } ground, Uneditable: { } uneditable }
            || SpawnKit.Blocks(space.Stated, space.Standing?.Build).Count == 0) return null;
        var closed = TeamWays.Closed(space, null);
        return
        [
            .. Columns.Of(ground.Select(place => (Column)place.Cell)).Intersect(uneditable)
                .Except(closed.Aggregate(Columns.Empty, (all, area) => all.Union(area)))
                .Components(Neighbours.Eight).OrderByDescending(patch => patch.Count),
        ];
    }
}
