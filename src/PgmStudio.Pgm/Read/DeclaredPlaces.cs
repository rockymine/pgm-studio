using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm;

/// <summary>One box a map declares a goal or a spawn in.</summary>
/// <param name="Kind">What stands there, a word of <see cref="PieceKinds"/>.</param>
/// <param name="Name">The goal's name, the wool's dye or the spawn's team.</param>
/// <param name="Team">The team it belongs to, or empty.</param>
/// <param name="Box">The blocks it covers.</param>
/// <param name="IsPoint">Whether the map states a point and no region.</param>
public sealed record DeclaredPlace(string Kind, string Name, string Team, BlockCuboid Box, bool IsPoint = false);

/// <summary>The goals and spawns a parsed map declares, as boxes of blocks.</summary>
public static class DeclaredPlaces
{
    /// <summary>Every objective destroyable, core, spawn and wool, in that order; a region of no box gives none.</summary>
    public static IReadOnlyList<DeclaredPlace> Of(MapXml map)
    {
        IEnumerable<DeclaredPlace> In(string kind, string name, string team, IEnumerable<BlockCuboid> boxes) =>
            boxes.Select(box => new DeclaredPlace(kind, name, team, box));

        return
        [
            .. map.Destroyables.Where(goal => goal.IsObjective).SelectMany(goal => In(PieceKinds.Destroyable, goal.Name, goal.Owner, RegionBoxes.Of(map.Regions, goal.RegionId))),
            .. map.Cores.SelectMany(core => In(PieceKinds.Core, core.Name, core.Owner, RegionBoxes.Of(map.Regions, core.RegionId))),
            .. map.Spawns.SelectMany(spawn => spawn.Regions.SelectMany(place => place.Region is { Type: "point", PosX: { } x, PosY: { } y, PosZ: { } z }
                ? [new DeclaredPlace(PieceKinds.Spawn, spawn.Team, spawn.Team, At(new Vec3(x, y, z)), IsPoint: true)]
                : In(PieceKinds.Spawn, spawn.Team, spawn.Team, RegionBoxes.Of(map.Regions, place.Region)))),
            .. map.Wools.SelectMany(wool => wool.WoolRoomRegion is { Length: > 0 } room
                ? In(PieceKinds.WoolRoom, wool.Color, "", RegionBoxes.Of(map.Regions, room))
                : [new DeclaredPlace(PieceKinds.WoolRoom, wool.Color, "", At(wool.Location), IsPoint: true)]),
        ];
    }

    private static BlockCuboid At(Vec3 point)
    {
        var (x, y, z) = Column.BlockHolding(point.X, point.Y, point.Z);
        return BlockCuboid.FromLast(x, y, z, x, y, z);
    }
}
