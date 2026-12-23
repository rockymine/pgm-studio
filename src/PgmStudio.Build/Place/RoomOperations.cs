using PgmStudio.Build.Houses;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Stamping;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>Builds wool rooms and spawns: the room first, and what is played in it as a piece of its own.</summary>
public static class RoomOperations
{
    /// <summary>Lays a wool room's foundation and house.</summary>
    public static void WoolRoom(BuildSite site, Piece piece, WoolIntent wool)
    {
        var room = RoomOf(site, wool, out var unjoined);
        site.Answers.AddRange(unjoined);
        site.WoolDoors.UnionWith(WoolStructureStamper.StampShell(site.World, room, site.Log, piece.Id).Select(door => (door.X, door.Y, door.Z)));
        Level(site, piece, room.Frame, room.FloorY, room.Ground, room.Wings);
    }

    /// <summary>Lays a pad and what stands on its floor into the floor of its room, as the room's own.</summary>
    public static void Pad(BuildSite site, Piece piece)
    {
        var room = piece.Parent!.Value;
        site.Place(RecipeCatalogue.Build(piece), piece with { Id = room, Placement = piece.Placement with { Height = new Height.Absolute(site.RoomFloors[room]) } });
    }

    /// <summary>Stands the monument of a wool on the floor of its room.</summary>
    public static void Monument(BuildSite site, Piece piece) =>
        site.Lay(piece with { Placement = piece.Placement with { Height = new Height.Absolute(site.RoomFloors[piece.Parent!.Value] + 1) } });

    /// <summary>Lays a spawn's house.</summary>
    public static void Spawn(BuildSite site, Piece piece, SpawnIntent spawn)
    {
        var room = RoomOf(site, spawn, out var unjoined);
        site.Answers.AddRange(unjoined);
        SpawnStructureStamper.StampShell(site.World, room, site.Log, piece.Id);
        Level(site, piece, room.Frame, room.FloorY, site.Terrain.SurfaceFor(spawn.Layer), room.Wings);
    }

    private static WoolStructure RoomOf(BuildSite site, WoolIntent wool, out IReadOnlyList<Finding> unjoined)
    {
        var options = site.Map.Options;
        var shell = RoomStyleScope.StyleOf(wool.House, options.Shells.Wool, HouseStyle.Wool);
        var carry = site.Map.CarryTo(wool.Stamp.Image);
        var frame = RoomFraming.WoolFrame(wool, options.Shells.Wool, site.Standing.DoorsOf(wool));
        var ground = site.Terrain.SurfaceFor(wool.Layer);
        (var wings, unjoined) = RoomHouses.Of(wool.House, frame, wool.Protection, wool.Id, carry.Turn);
        return new WoolStructure
        {
            Frame = frame, FloorY = RoomFraming.FrameFloor(frame, ground, shell), WoolSlug = TeamColours.SlugOf(wool, site.Map.Intent.Teams),
            Ground = ground, Shell = shell, Wings = wings, Carry = carry,
        };
    }

    private static SpawnStructure RoomOf(BuildSite site, SpawnIntent spawn, out IReadOnlyList<Finding> unjoined)
    {
        var options = site.Map.Options;
        var teams = site.Map.Intent.Teams;
        var shell = RoomStyleScope.StyleOf(spawn.House, options.Shells.Spawn, HouseStyle.Spawn);
        var carry = site.Map.CarryTo(spawn.Stamp.Image);
        var frame = RoomFraming.SpawnRoom(spawn, options.Shells.Spawn).Frame;
        (var wings, unjoined) = RoomHouses.Of(spawn.House, frame, spawn.Protection, spawn.Id, carry.Turn);
        return new SpawnStructure
        {
            Frame = frame, FloorY = RoomFraming.FrameFloor(frame, site.Terrain.SurfaceFor(spawn.Layer), shell),
            TeamColor = TeamColours.DamageOf(spawn.Team, teams),
            Shell = shell, Wings = wings, Carry = carry,
        };
    }

    private static void Level(BuildSite site, Piece room, RoomFrame frame, int floor, IReadOnlyDictionary<(int X, int Z), int> ground, IReadOnlyList<Wing> wings)
    {
        site.RoomFloors[room.Id] = floor;
        site.Log.List(room with { Placement = room.Placement with { Height = new Height.Absolute(floor) } });
        foreach (var (minX, minZ, maxX, maxZ) in wings.Skip(1).Select(wing => wing.Rect).Prepend(frame.Footprint))
            foreach (var (cell, top) in StructureStamper.FoundationTops(ground, minX, minZ, maxX, maxZ))
                if (!site.Plinths.TryGetValue(cell, out var held) || top > held) site.Plinths[cell] = top;
    }
}
