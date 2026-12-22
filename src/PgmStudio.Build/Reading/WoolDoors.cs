using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Build.Reading;

/// <summary>
/// The door a wool room stating none is cut with: one, centred on the side of its region that meets the most
/// ground — terrain the layout builds or a build area — just outside it, the side nearer the board's centre on a
/// tie. A house is entered one or two ways, so a room is never given a door on every wall for want of one stated.
/// </summary>
public static class WoolDoors
{
    /// <summary>The doors of each wool over a layout: the stated ones, or the one read off the ground it builds.</summary>
    public static Func<WoolIntent, IReadOnlyList<StatedDoor>> Over(string layoutJson, MapIntent intent)
    {
        var ground = new Lazy<Func<(int X, int Z), bool>>(() => Ground(layoutJson, intent));
        var symmetry = intent.Symmetry ?? SketchLayout.Parse(layoutJson)?.Setup?.Board;
        var centre = (symmetry?.CenterX ?? 0, symmetry?.CenterZ ?? 0);
        return wool => wool.Doors.Count > 0 || wool.Protection.Count == 0
            ? wool.Doors
            : [StatedDoor.Centred(Side(wool.Protection, ground.Value, centre))];
    }

    /// <summary>The side of a wool's regions whose outside meets the most ground, the one facing the centre on a tie.</summary>
    public static Side Side(IReadOnlyList<Rectangle> regions, Func<(int X, int Z), bool> ground, (double X, double Z) centre)
    {
        var (minX, minZ, maxX, maxZ) = RegionSpan.Around(regions);
        bool Inside((int X, int Z) cell) => regions.Any(r => RegionSpan.HoldsBlock(r, cell.X, cell.Z));
        IEnumerable<(int, int)> Outside(Side edge) => edge switch
        {
            PgmStudio.Geom.Side.North => Enumerable.Range(minX, maxX - minX).Select(x => (x, minZ - 1)),
            PgmStudio.Geom.Side.South => Enumerable.Range(minX, maxX - minX).Select(x => (x, maxZ)),
            PgmStudio.Geom.Side.West => Enumerable.Range(minZ, maxZ - minZ).Select(z => (minX - 1, z)),
            _ => Enumerable.Range(minZ, maxZ - minZ).Select(z => (maxX, z)),
        };
        double towardX = centre.X - (minX + maxX) / 2.0, towardZ = centre.Z - (minZ + maxZ) / 2.0;
        return Sides.All
            .OrderByDescending(edge => Outside(edge).Count(cell => !Inside(cell) && ground(cell)))
            .ThenByDescending(edge => edge.Outward().X * towardX + edge.Outward().Z * towardZ)
            .First();
    }

    /// <summary>The ground a door can open onto: every column the layout builds and every block of a build
    /// area.</summary>
    public static Func<(int X, int Z), bool> Ground(string layoutJson, MapIntent intent)
    {
        var cells = SketchRasterizer.Rasterize(layoutJson).ToHashSet();
        foreach (var area in intent.Build?.Areas ?? [])
            cells.UnionWith(area.Cells());
        return cells.Contains;
    }

    /// <summary>The doors a room is built with over a layout, whether it states them, or the refusal.</summary>
    public static (IReadOnlyList<StatedDoor>? Doors, bool Stated, Findings Refused) Built(MapIntent intent, string id, string? layoutJson)
    {
        if (intent.Spawns.FirstOrDefault(spawn => spawn.Id == id) is { } spawn)
            return spawn.Doors.Count > 0
                ? (spawn.Doors, true, Findings.None)
                : ([.. spawn.AskedDoors().Select(door => StatedDoor.Centred(door.Edge))], false, Findings.None);
        if ((intent.Wools ?? []).FirstOrDefault(wool => wool.Id == id) is { } wool)
        {
            if (wool.Doors.Count > 0) return (wool.Doors, true, Findings.None);
            var settled = layoutJson is null
                ? [StatedDoor.Centred(WoolDoors.Side(wool.Protection, _ => false, (0, 0)))]
                : Over(layoutJson, intent)(wool);
            return (settled, false, Findings.None);
        }
        return (null, false, PlayIds.NoSuchRoom(id));
    }
}
