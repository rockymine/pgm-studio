using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Reading;

/// <summary>Reads the wool rooms and the spawns of a map into houses, each image where it stands.</summary>
public static class RoomPieces
{
    /// <summary>The room of a wool.</summary>
    public static Piece Of(ReadMap map, WoolIntent wool) =>
        Room(map, wool.Stamp, FrameOf(map, wool), WingsOf(map, wool.House, FrameOf(map, wool), wool.Protection, wool.Stamp, wool.Id).Wings, RoomStyleScope.ShellOf(wool.House, map.Options.Shells.Wool, RoomShell.Wool),
            WoolColors.DamageOf(TeamColours.SlugOf(wool, map.Intent.Teams)), wool.Layer, levels: true);

    /// <summary>The room of a spawn, its doorway always open.</summary>
    public static Piece Of(ReadMap map, SpawnIntent spawn)
    {
        var shell = RoomStyleScope.ShellOf(spawn.House, map.Options.Shells.Spawn, RoomShell.Spawn);
        return Room(map, spawn.Stamp, FrameOf(map, spawn), WingsOf(map, spawn.House, FrameOf(map, spawn), spawn.Protection, spawn.Stamp, spawn.Id).Wings,
            shell is null ? null : shell with { Style = shell.Style with { Doorway = shell.Style.Doorway with { Door = DoorMaterial.Air } } },
            TeamColours.DamageOf(spawn.Team, map.Intent.Teams), spawn.Layer, levels: false);
    }

    /// <summary>What is wrong with the wings joined to the rooms.</summary>
    public static IEnumerable<Finding> Raised(ReadMap map) =>
        (map.Intent.Wools ?? []).Select(wool => WingsOf(map, wool.House, FrameOf(map, wool), wool.Protection, wool.Stamp, wool.Id))
            .Concat(map.Intent.Spawns.Select(spawn => WingsOf(map, spawn.House, FrameOf(map, spawn), spawn.Protection, spawn.Stamp, spawn.Id)))
            .SelectMany(read => read.Raised);

    /// <summary>The frame the room of a wool is built on.</summary>
    public static RoomFrame FrameOf(ReadMap map, WoolIntent wool) =>
        RoomFraming.WoolFrame(wool, map.Options.Shells.Wool?.Style, map.Options.DoorsOf?.Invoke(wool));

    private static RoomFrame FrameOf(ReadMap map, SpawnIntent spawn) => RoomFraming.SpawnRoom(spawn, map.Options.Shells.Spawn?.Style).Frame;

    private static (IReadOnlyList<Wing> Wings, IReadOnlyList<Finding> Raised) WingsOf(ReadMap map, RoomHouse? house, RoomFrame frame, IReadOnlyList<RegionRing> region, PieceId room, string owner) =>
        RoomHouses.Of(house, frame, region, owner, map.CarryTo(room.Image).Turn);

    private static Piece Room(ReadMap map, PieceId room, RoomFrame frame, IReadOnlyList<Wing> wings, RoomShell? shell, int color, string? layer, bool levels)
    {
        IReadOnlyList<ColumnRect> plan = [frame.Footprint, .. wings.Skip(1).Select(wing => wing.Rect)];
        var carry = map.CarryTo(room.Image);
        var placed = new Frame(map.Fold.Middle(plan.Aggregate((all, rect) => all.Around(rect)), room.Image), carry.Turn);
        return new Piece(room.For(PieceKinds.House), new Placement(placed, new Height.Area(-1)), Settings: new RoomSettings([.. plan.Select(placed.ToLocal)], RoomFraming.ReachOf(frame, shell?.Style),
            shell is not null && frame.Wall > 0 ? StatedHouse.OfRoom(frame, wings, 0, shell.Style, shell.Paint, color, carry) : null, levels, layer), Use: room.Kind);
    }
}
