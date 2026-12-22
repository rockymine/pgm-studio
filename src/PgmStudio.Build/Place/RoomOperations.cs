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
        Answer(site, "wool", wool.Owner, room.Frame, unjoined);
        site.WoolDoors.UnionWith(WoolStructureStamper.StampShell(site.World, room, site.Log, piece.Id));
        Level(site, room.Frame, room.Ground, room.Wings);
    }

    /// <summary>Lays a wool's pad and the chests of its room.</summary>
    public static void WoolSpawn(BuildSite site, Piece piece, WoolIntent wool) =>
        WoolStructureStamper.StampContents(site.World, RoomOf(site, wool, out _), site.Log, piece.Parent!.Value, site.Map.Options.Loadouts);

    /// <summary>Lays a spawn's house.</summary>
    public static void Spawn(BuildSite site, Piece piece, SpawnIntent spawn)
    {
        var room = RoomOf(site, spawn, out var unjoined);
        Answer(site, "spawn", spawn.Team, room.Frame, unjoined);
        SpawnStructureStamper.StampShell(site.World, room, site.Log, piece.Id);
        Level(site, room.Frame, site.Terrain.SurfaceFor(spawn.Layer), room.Wings);
    }

    /// <summary>Lays a spawn's pad and the monuments of its team.</summary>
    public static void SpawnPoint(BuildSite site, Piece piece, SpawnIntent spawn) =>
        SpawnStructureStamper.StampContents(site.World, RoomOf(site, spawn, out _), site.Log, piece.Parent!.Value);

    private static WoolStructure RoomOf(BuildSite site, WoolIntent wool, out IReadOnlyList<Finding> unjoined)
    {
        var options = site.Map.Options;
        var shell = RoomStyleScope.StyleOf(wool.House, options.Shells.Wool, HouseStyle.Wool);
        var frame = RoomFraming.WoolFrame(wool, options.Shells.Wool, site.Standing.DoorsOf(wool));
        var ground = site.Terrain.SurfaceFor(wool.Layer);
        (var wings, unjoined) = RoomHouses.Of(wool.House, frame, wool.Protection, wool.Id, options.Symmetry.ImageTurn(wool.Stamp.Image));
        return new WoolStructure
        {
            Frame = frame, FloorY = RoomFraming.FrameFloor(frame, ground, shell), WoolSlug = TeamColours.SlugOf(wool, site.Map.Intent.Teams),
            Ground = ground, Under = site.Terrain.Under(wool.Layer), Shell = shell, Wings = wings, Symmetry = options.Symmetry,
            Chests = StampSwitches.On(wool.StampsOff, StampSwitches.Loot) ? RoomHouse.Interior(wool.House, frame, out _).Chests : [],
        };
    }

    private static SpawnStructure RoomOf(BuildSite site, SpawnIntent spawn, out IReadOnlyList<Finding> unjoined)
    {
        var options = site.Map.Options;
        var teams = site.Map.Intent.Teams;
        var shell = RoomStyleScope.StyleOf(spawn.House, options.Shells.Spawn, HouseStyle.Spawn);
        var frame = RoomFraming.SpawnRoom(spawn, options.Shells.Spawn).Frame;
        (var wings, unjoined) = RoomHouses.Of(spawn.House, frame, spawn.Protection, spawn.Id, options.Symmetry.ImageTurn(spawn.Stamp.Image));
        return new SpawnStructure
        {
            Frame = frame, FloorY = RoomFraming.FrameFloor(frame, site.Terrain.SurfaceFor(spawn.Layer), shell),
            TeamColor = TeamColours.DamageOf(spawn.Team, teams),
            CapturedWools = [.. site.Standing.CapturedBy(spawn.Team).Select(wool => TeamColours.SlugOf(wool, teams))],
            Shell = shell, Wings = wings, Symmetry = options.Symmetry,
            Seats = RoomHouse.Interior(spawn.House, frame, out _).Monuments,
        };
    }

    private static void Answer(BuildSite site, string kind, string owner, RoomFrame frame, IReadOnlyList<Finding> unjoined)
    {
        if (frame.Footprint.LongSide > RoomFrames.FootprintCap)
            site.Answers.Add(new Finding(RoomFrameRules.RoomIsAField,
                $"the {kind} room for '{owner}' is {frame.Width} by {frame.Length} blocks, "
                + $"more than {RoomFrames.FootprintCap} by {RoomFrames.FootprintCap} blocks",
                Severity.Complaint, Subjects: [owner]));
        site.Answers.AddRange(unjoined);
    }

    private static void Level(BuildSite site, RoomFrame frame, IReadOnlyDictionary<(int X, int Z), int> ground, IReadOnlyList<Wing> wings)
    {
        foreach (var (minX, minZ, maxX, maxZ) in wings.Skip(1).Select(wing => ColumnRect.FromLast(wing.MinX, wing.MinZ, wing.MaxX, wing.MaxZ)).Prepend(frame.Footprint))
            foreach (var (cell, top) in StructureStamper.FoundationTops(ground, minX, minZ, maxX, maxZ))
                if (!site.Plinths.TryGetValue(cell, out var held) || top > held) site.Plinths[cell] = top;
    }
}
