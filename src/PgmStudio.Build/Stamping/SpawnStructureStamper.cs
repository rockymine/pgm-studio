using PgmStudio.World;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Houses;

namespace PgmStudio.Build.Stamping;

/// <summary>The building of a spawn, its doorway always open.</summary>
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

    /// <summary>The building around the spawn, or null for a spawn on open ground — and one is raised only
    /// where the <see cref="Frame"/> has walls to raise it on. A house style rather than a room style, for the
    /// reason a wool structure's is: this is the stamping shape.</summary>
    public HouseStyle? Shell { get; init; } = HouseStyle.Spawn;

    /// <inheritdoc cref="WoolStructure.Wings"/>
    public IReadOnlyList<Wing> Wings { get; init; } = [];

    /// <inheritdoc cref="WoolStructure.Carry"/>
    public Frame Carry { get; init; }
}

/// <summary>Stamps a <see cref="SpawnStructure"/> (docs/world-export/sketch-world-export.md §2–3).</summary>
public static class SpawnStructureStamper
{
    /// <summary>Lays the spawn's foundation and, on a walled frame, its house with an open doorway, for <paramref name="spawn"/>.</summary>
    public static void StampShell(VoxelWorld world, SpawnStructure room, WorldProvenance record, PieceId spawn)
    {
        var frame = room.Frame;
        if (room.Ground is { } ground)
        {
            StructureStamper.StampFoundation(world, ground, frame.MinX, frame.MinZ, frame.MaxX, frame.MaxZ, record, spawn);
            foreach (var wing in room.Wings.Skip(1))
                StructureStamper.StampFoundation(world, ground, wing.Rect.MinX, wing.Rect.MinZ, wing.Rect.MaxX, wing.Rect.MaxZ, record, spawn);
        }
        if (room.Shell is not { } shell || frame.Wall <= 0) return;
        var house = StatedHouse.OfRoom(frame, room.Wings, room.FloorY,
            shell with { Doorway = shell.Doorway with { Door = DoorMaterial.Air } }, room.TeamColor, room.Carry);
        HouseRecipe.Place(world, record, new Piece(spawn, HouseRecipe.PlacementOf(house, room.Carry)), house, room.Carry);
    }
}
