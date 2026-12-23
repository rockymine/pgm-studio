using PgmStudio.Geom;
using PgmStudio.World;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Houses;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Stamping;

/// <summary>The building of a wool room: the foundation it stands on and the house around it.</summary>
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

    /// <summary>The building around the wool, or null for wool on open ground — and one is raised only where
    /// the <see cref="Frame"/> has walls to raise it on. A house style rather than a room style, because this
    /// is the stamping shape: a stored room style reaches it through <c>HouseStyle.AsHouse</c>, and a caller
    /// that wants a gabled roof over its wool can simply say so.</summary>
    public HouseStyle? Shell { get; init; } = HouseStyle.Wool;

    /// <summary>The room's house where it has more than the frame: the frame's own wing first, then the wings
    /// joined to it, max-inclusive. Empty stamps the frame alone.</summary>
    public IReadOnlyList<Wing> Wings { get; init; } = [];

    /// <summary>The frame that carries the room as its author stated it onto this image of it.</summary>
    public Frame Carry { get; init; }
}

/// <summary>Stamps a <see cref="WoolStructure"/> (docs/world-export/sketch-world-export.md §2).</summary>
public static class WoolStructureStamper
{
    /// <summary>Lays the wool room's foundation and, on a walled frame, its house for <paramref name="thing"/>; answers its filled doorway blocks.</summary>
    public static IReadOnlyList<LaidBlock> StampShell(VoxelWorld world, WoolStructure room, WorldProvenance record, PieceId thing)
    {
        var frame = room.Frame;
        StructureStamper.StampFoundation(world, room.Ground, frame.MinX, frame.MinZ, frame.MaxX, frame.MaxZ, record, thing);
        foreach (var wing in room.Wings.Skip(1))
            StructureStamper.StampFoundation(world, room.Ground, wing.Rect.MinX, wing.Rect.MinZ, wing.Rect.MaxX, wing.Rect.MaxZ, record, thing);
        if (room.Shell is not { } shell || frame.Wall <= 0) return [];
        var house = StatedHouse.OfRoom(frame, room.Wings, room.FloorY, shell, WoolColors.DamageOf(room.WoolSlug), room.Carry);
        return HouseRecipe.Place(world, record, new Piece(thing, HouseRecipe.PlacementOf(house, room.Carry)), house, room.Carry);
    }
}
