using PgmStudio.Geom;
using PgmStudio.World;
using PgmStudio.Domain;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Houses;

namespace PgmStudio.Build.Stamping;

/// <summary>
/// A wool structure, named by the parts a wool room is made of rather than assembled at each call site.
///
/// <para><b>Three of them are the room and are always stamped:</b> the foundation it stands on, the wool
/// itself, and — where the plan gives one — the entrance line marking its approach. A room missing the
/// foundation or the wool is not a wool room; it is a shed, or a decoration.</para>
///
/// <para><b>Two are dressing and may be left off:</b> the <see cref="Shell"/> around it and the
/// <see cref="Chests"/> inside it. No shell is wool standing on open ground, which a map may want; no chests
/// is a room whose region hands a kit at the door instead of stocking a corner. Both default on, because that
/// is what a wool room usually is.</para>
///
/// <para>The foundation and the entrance line carry their own geometry rather than deriving it here: a
/// foundation needs the terrain's surface to know how deep to reach, and an entrance line is a plan fact — it
/// runs along the piece's frontline edge and is fanned across the symmetry orbit, neither of which a room can
/// see from its own footprint.</para>
/// </summary>
public sealed record WoolStructure
{
    public required RoomFrame Frame { get; init; }

    /// <summary>The course players walk on inside it.</summary>
    public required int FloorY { get; init; }

    /// <summary>Which wool this room gives out — the colour of its pad, and what the XML names.</summary>
    public required string WoolSlug { get; init; }

    /// <summary>The surface height under the footprint, one top per cell — what the stamp levels its floor
    /// against and what the plinth is filled up to.</summary>
    public required IReadOnlyDictionary<(int X, int Z), int> Ground { get; init; }

    /// <summary>The entrance row, as a pair of block ends sharing an axis.</summary>
    public (int X1, int Z1, int X2, int Z2)? Entrance { get; init; }

    /// <summary>The building around the wool, or null for wool on open ground — and one is raised only where
    /// the <see cref="Frame"/> has walls to raise it on. A house style rather than a room style, because this
    /// is the stamping shape: a stored room style reaches it through <c>HouseStyle.AsHouse</c>, and a caller
    /// that wants a gabled roof over its wool can simply say so.</summary>
    public HouseStyle? Shell { get; init; } = HouseStyle.Wool;

    /// <summary>The chest stacks inside it, or null for the ones its <see cref="Frame"/> derives
    /// (<see cref="RoomFrames.Interior"/>); empty stocks none.</summary>
    public IReadOnlyList<ChestStack>? Chests { get; init; }

    /// <summary>The room's house where it has more than the frame: the frame's own wing first, then the wings
    /// joined to it, max-inclusive. Empty stamps the frame alone.</summary>
    public IReadOnlyList<Wing> Wings { get; init; } = [];
}

/// <summary>Stamps a <see cref="WoolStructure"/> (docs/world-export/sketch-world-export.md §2).</summary>
public static class WoolStructureStamper
{
    /// <summary>The whole room: its shell (<see cref="StampShell"/>), then what is played in it
    /// (<see cref="StampContents"/>).</summary>
    public static PlacedPad Stamp(VoxelWorld world, WoolStructure room)
    {
        StampShell(world, room);
        return StampContents(world, room);
    }

    /// <summary>The building the room is: its foundation and, where the frame carries walls, its house.
    /// Answers the blocks its doorways were filled with, which the wool room's block rule lets a player break
    /// (<c>WoolGenerator</c>), so a walk passes them.</summary>
    public static IReadOnlyList<(int X, int Y, int Z)> StampShell(VoxelWorld world, WoolStructure room)
    {
        var frame = room.Frame;
        StructureStamper.StampFoundation(world, room.Ground, frame.MinX, frame.MinZ, frame.MaxX, frame.MaxZ);
        foreach (var wing in room.Wings.Skip(1))
            StructureStamper.StampFoundation(world, room.Ground, wing.MinX, wing.MinZ, wing.MaxX + 1, wing.MaxZ + 1);

        // The frame says whether a building stands here, not the binding: a footprint that cannot carry walls
        // resolves with none (WX2), and stamping a style onto it would raise a house the room has no floor
        // for. The wool, the chests and the foundation are what a room is and go down either way.
        return room.Shell is { } shell && frame.Wall > 0
            ? HouseStamper.Stamp(world, frame, room.FloorY, shell, BlockColors.BlockDamage(room.WoolSlug), room.Wings)
            : [];
    }

    /// <summary>What the room is played with: the wool pad, the chests and the entrance line. After the shell,
    /// so the pad is the floor the room's point sits on rather than whatever a style laid.</summary>
    public static PlacedPad StampContents(VoxelWorld world, WoolStructure room)
    {
        var frame = room.Frame;
        var placed = PadStamp.Lay(world, frame.Pad, room.FloorY, Blocks.Wool,
            BlockColors.BlockDamage(room.WoolSlug));

        WoolChests.Stamp(world, room.Chests ?? RoomFrames.Interior(frame, null, null, out _).Chests, room.FloorY);
        if (room.Entrance is { } line)
        {
            var (x, z) = ColumnRect.Around([(line.X1, line.Z1), (line.X2, line.Z2)]).Centre;
            Placer.Place(world, null, StructureStamper.RedstoneLine(line.X1 - x, line.Z1 - z, line.X2 - x, line.Z2 - z),
                new Placement(null, ProvenancePass.Structure, x, z, new Height.Local(0)), room.Ground);
        }

        return placed;
    }
}
