using PgmStudio.World;
using PgmStudio.Domain;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Houses;

namespace PgmStudio.Build.Stamping;

/// <summary>
/// A team's spawn structure, named by its parts the same way a <see cref="WoolStructure"/> is.
///
/// <para>The <b>spawn point</b> is the room — a pad in the team's colour is what a player comes into the world
/// on, and everything else is optional around it. The <see cref="Shell"/> may be left off for a spawn on open
/// ground, and <see cref="CapturedWools"/> may be empty for a team with nothing to capture there.</para>
///
/// <para>A spawn's doorway is always open whatever the bound style says, because a player spawning in has to
/// be able to walk straight out and the spawn-protection rule already keeps enemies from walking in.</para>
/// </summary>
public sealed record SpawnStructure
{
    public required RoomFrame Frame { get; init; }

    public required int FloorY { get; init; }

    /// <summary>The team's colour, on the 0–15 wool scale — the pad's own material and the tint channel every
    /// team-tinted course in the shell reads.</summary>
    public required int TeamColor { get; init; }

    /// <summary>The terrain it stands on, or null to leave the ground as it is — a spawn on a plateau the plan
    /// already raised needs no foundation of its own.</summary>
    public IReadOnlyDictionary<(int X, int Z), int>? Ground { get; init; }

    /// <summary>The wools this team must capture, one monument seat each, in <see cref="Seats"/> order.</summary>
    public IReadOnlyList<string> CapturedWools { get; init; } = [];

    /// <summary>The monument seats the room offers, in the order its captured wools take them, or null for the
    /// ones its <see cref="Frame"/> derives (<see cref="RoomFrames.Interior"/>): the door-wall corners, the
    /// back-wall corners, then the back wall filling inward and the door wall.</summary>
    public IReadOnlyList<MonumentSlot>? Seats { get; init; }

    /// <summary>The building around the spawn, or null for a spawn on open ground — and one is raised only
    /// where the <see cref="Frame"/> has walls to raise it on. A house style rather than a room style, for the
    /// reason a wool structure's is: this is the stamping shape.</summary>
    public HouseStyle? Shell { get; init; } = HouseStyle.Spawn;

    /// <inheritdoc cref="WoolStructure.Wings"/>
    public IReadOnlyList<Wing> Wings { get; init; } = [];
}

/// <summary>What one spawn structure placed: where the team comes in, and the thing of every monument it carries.</summary>
public sealed record PlacedSpawn(PlacedPad Point, IReadOnlyList<StampId> Monuments);

/// <summary>Stamps a <see cref="SpawnStructure"/> (docs/world-export/sketch-world-export.md §2–3).</summary>
public static class SpawnStructureStamper
{
    /// <summary>The spawn room's shell, then its contents, each monument claimed in <paramref name="record"/>.</summary>
    public static PlacedSpawn Stamp(VoxelWorld world, SpawnStructure room, WorldProvenance record, StampId spawn)
    {
        StampShell(world, room);
        return StampContents(world, room, record, spawn);
    }

    /// <summary>The building the room is: its foundation and, where the frame carries walls, its house with an
    /// open doorway.</summary>
    public static void StampShell(VoxelWorld world, SpawnStructure room)
    {
        var frame = room.Frame;
        if (room.Ground is { } ground)
        {
            StructureStamper.StampFoundation(world, ground, frame.MinX, frame.MinZ, frame.MaxX, frame.MaxZ);
            foreach (var wing in room.Wings.Skip(1))
                StructureStamper.StampFoundation(world, ground, wing.MinX, wing.MinZ, wing.MaxX + 1, wing.MaxZ + 1);
        }

        // The frame says whether a building stands here, not the binding: a footprint that cannot carry walls
        // resolves with none (WX2), and stamping a style onto it would raise a house the room has no floor
        // for. The spawn point and the monuments are what a room is and go down either way.
        if (room.Shell is { } shell && frame.Wall > 0)
            HouseStamper.Stamp(world, frame, room.FloorY,
                shell with { Doorway = shell.Doorway with { Door = DoorMaterial.Air } }, room.TeamColor, room.Wings);
    }

    /// <summary>The room's contents as one recipe: the spawn's pad, with a monument thing set in per captured wool.</summary>
    public static PlacedSpawn StampContents(VoxelWorld world, SpawnStructure room, WorldProvenance record, StampId spawn)
    {
        var frame = room.Frame;
        var (ax, az) = PadStamp.Anchor(frame.Pad);
        var pieces = new List<StampPiece>(PadStamp.Pad(frame.Pad.Size, Blocks.Wool, room.TeamColor).Parts);
        var slots = room.Seats ?? RoomFrames.Interior(frame, null, null, out _).Monuments;
        var monuments = new List<StampId>();
        for (var i = 0; i < room.CapturedWools.Count && i < slots.Count; i++)
        {
            var slot = slots[i];
            var owner = MonumentStamper.OwnerOf(spawn, i);
            pieces.Add(new StampInStamp(MonumentStamper.Kind, MonumentStamper.Monument(room.CapturedWools[i], slot.Wall),
                slot.X - ax, 1, slot.Z - az, Thing: owner));
            monuments.Add(owner);
        }
        Placer.Place(world, record, new Stamp(pieces),
            new Placement(spawn, ProvenancePass.Structure, ax, az, new Height.Absolute(room.FloorY)));
        var point = new PlacedPad(frame.Pad.CenterX, room.FloorY + 1, frame.Pad.CenterZ);
        return new PlacedSpawn(point, monuments);
    }
}
