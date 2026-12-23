using PgmStudio.Criteria;
using PgmStudio.Build.Houses;
using PgmStudio.Build.Sketch;
using PgmStudio.Build.Stamping;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>The frame each room of an intent is built on, read from its region, its house and its shell.</summary>
public static class RoomFraming
{
    /// <summary>The inclusive footprints of the iron cubes that regrow, none where the intent states none.</summary>
    public static IReadOnlyList<(int MinX, int MinZ, int MaxX, int MaxZ)> RenewableCubeFootprints(
        MapIntent intent, RoomShells shells)
    {
        var footprints = new List<(int MinX, int MinZ, int MaxX, int MaxZ)>();
        foreach (var s in intent.Spawns)
            foreach (var iron in SpawnRoom(s, shells.Spawn).Iron)
                if (iron.Placeable)
                    footprints.Add((iron.MinX, iron.MinZ, iron.MinX + iron.Size - 1, iron.MinZ + iron.Size - 1));
        if (intent.Structures is { } structures)
            footprints.AddRange(structures.IronCubes.Where(c => c.Renew).Select(c =>
                (c.MinX, c.MinZ, c.MinX + RoomFrames.IronSpan - 1, c.MinZ + RoomFrames.IronSpan - 1)));
        return footprints;
    }

    /// <summary>The course nearest <paramref name="y"/> from which a shell's highest roof still ends inside the world.</summary>
    public static int SafeFloor(
        int y, HouseStyle? style = null, int width = 0, int depth = 0, Side? front = null)
        => Math.Clamp(y, 1, VoxelWorld.MaxHeight - 1 - (style is null
            ? HouseStyle.MaxTopCourse
            : style.TopCourseOver(width, depth, front)));

    /// <summary>The floor of a shell: the top course of the highest ground under its footprint, so it lies flush.</summary>
    public static int FrameFloor(
        RoomFrame frame, IReadOnlyDictionary<(int X, int Z), int> surfaceTop, HouseStyle? style = null)
        => SafeFloor(
            PositionSnap.SurfaceYOver(surfaceTop, Columns.Of(new ColumnRect(frame.MinX, frame.MinZ, frame.MaxX, frame.MaxZ)), 1) - 1,
            style, frame.Width, frame.Length,
            frame.Doors.Count > 0 ? frame.Doors[0].Edge : null);

    /// <summary>How far over its floor a hall's roof lies at a wool room: its shell's height, else the least.</summary>
    public static int ShellClearance(WoolIntent wool, HouseStyle? woolStyle)
    {
        if (RoomStyleScope.StyleOf(wool.House, woolStyle, HouseStyle.Wool) is not { } shell)
            return EnclosureLimits.Clearance.Lowest;
        var frame = WoolFrame(wool, woolStyle);
        return shell.TopCourseOver(frame.Width, frame.Length, frame.Doors.Count > 0 ? frame.Doors[0].Edge : null);
    }

    /// <summary>The frame a wool's room is stamped on: its region's, or the default one round its marker.</summary>
    public static RoomFrame WoolFrame(WoolIntent w, HouseStyle? mapStyle, IReadOnlyList<StatedDoor>? doors = null) =>
        UnreflectedWoolFrame(w, RoomStyleScope.StyleOf(w.House, mapStyle, HouseStyle.Wool), doors ?? w.Doors)
            with { Reflected = w.Reflected };

    private static RoomFrame UnreflectedWoolFrame(WoolIntent w, HouseStyle? style, IReadOnlyList<StatedDoor> doors) =>
        ResolvedWool(w, style, doors, out _) ?? DefaultFrame(w.Spawn.X, w.Spawn.Z, [], style);

    /// <summary>The frame of a wool on its region, or null where one of <paramref name="raised"/> refuses.</summary>
    public static RoomFrame? ResolvedWool(WoolIntent w, HouseStyle? style, IReadOnlyList<StatedDoor> doors, out Findings raised)
    {
        raised = Findings.None;
        if (Ground(w.Protection) is not { } ground) return null;
        var (markerX, markerZ) = PositionSnap.SnapHalfXZ(w.Spawn.X, w.Spawn.Z);
        return RoomFrames.Resolve(
            ground, StatedFootprint(w.House?.Room), style is not null, markerX, markerZ, CageDoors(w, doors), spawn: false,
            out raised, style?.Doorway.Width);
    }

    private static List<AskedDoor> CageDoors(WoolIntent w, IReadOnlyList<StatedDoor> doors) =>
        doors.Count > 0 ? StatedDoor.Asked(doors) : [new AskedDoor(Toward(w.Protection))];

    private static Side Toward(IReadOnlyList<RegionRing> regions) =>
        WoolDoors.Side(regions, _ => false, (0, 0));

    /// <summary>The frame a spawn's room is stamped on, with the iron cubes standing in the ring round it.</summary>
    public static ResolvedRoom SpawnRoom(SpawnIntent s, HouseStyle? mapStyle)
    {
        var room = UnreflectedSpawnRoom(s, RoomStyleScope.StyleOf(s.House, mapStyle, HouseStyle.Spawn));
        return room with { Frame = room.Frame with { Reflected = s.Reflected } };
    }

    private static ResolvedRoom UnreflectedSpawnRoom(SpawnIntent s, HouseStyle? style) =>
        ResolvedSpawn(s, style, out _)
        ?? new ResolvedRoom(DefaultFrame(s.Point.X, s.Point.Z, s.AskedDoors(), style), []);

    /// <summary>The room of a spawn on its region, or null where one of <paramref name="raised"/> refuses.</summary>
    public static ResolvedRoom? ResolvedSpawn(SpawnIntent s, HouseStyle? style, out Findings raised)
    {
        raised = Findings.None;
        if (Ground(s.Protection) is not { } ground) return null;
        var (markerX, markerZ) = PositionSnap.SnapHalfXZ(s.Point.X, s.Point.Z);
        return RoomFrames.ResolveRoom(
            ground, StatedFootprint(s.House?.Room), style is not null, markerX, markerZ, s.AskedDoors(), spawn: true,
            [.. s.Iron.Select(iron => PositionSnap.SnapHalfXZ(iron.X, iron.Z))], out raised, style?.Doorway.Width);
    }

    private static ColumnRect? Ground(IReadOnlyList<RegionRing> region) =>
        region.Bounds() is { } bounds ? RegionSpan.Blocks(bounds) : null;

    private static ColumnRect? StatedFootprint(Rectangle? rect) => rect is { } r
        ? RegionSpan.Blocks(r)
        : null;

    private static RoomFrame DefaultFrame(
        double x, double z, IReadOnlyList<AskedDoor> spawnDoors, HouseStyle? style)
    {
        var (anchorX, anchorZ) = ObjectiveFootprint.AnchorCell(new Pt(x, 0, z));
        var room = RoomFrames.Default(x, z);
        var piece = room.Grown(1);
        IReadOnlyList<AskedDoor> doors = spawnDoors.Count > 0 ? spawnDoors : [new AskedDoor(Toward([new Rectangle(piece.MinX, piece.MinZ, piece.MaxX, piece.MaxZ)]))];
        return RoomFrames.Resolve(piece, room, style is not null,
            anchorX, anchorZ, doors, spawn: spawnDoors.Count > 0, out _, style?.Doorway.Width)!;
    }
}
