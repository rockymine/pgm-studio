using PgmStudio.Geom;
using PgmStudio.World;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Houses;
using PgmStudio.Vocabulary;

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

    /// <summary>The first air courses of the layer it names, which its placements' ground stays under, or null for none.</summary>
    public IReadOnlyDictionary<(int X, int Z), int>? Under { get; init; }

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

    /// <summary>The frame that carries the room as its author stated it onto this image of it.</summary>
    public Frame Carry { get; init; }
}

/// <summary>Stamps a <see cref="WoolStructure"/> (docs/world-export/sketch-world-export.md §2).</summary>
public static class WoolStructureStamper
{
    /// <summary>The whole room: its shell (<see cref="StampShell"/>), then what is played in it, laid for <paramref name="thing"/>.</summary>
    public static PlacedPad Stamp(VoxelWorld world, WoolStructure room, WorldProvenance record, PieceId thing,
                                  ChestLoadouts loadouts)
    {
        StampShell(world, room, record, thing);
        return StampContents(world, room, record, thing, loadouts);
    }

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

    /// <summary>The room's contents as one recipe, the wool pad with its chest stacks set in, then its entrance line.</summary>
    public static PlacedPad StampContents(VoxelWorld world, WoolStructure room, WorldProvenance record, PieceId thing,
                                          ChestLoadouts loadouts)
    {
        var frame = room.Frame;
        var pad = new Frame(PadStamp.Anchor(frame.Pad));
        var pieces = new List<StampPiece>(PadStamp.Pad(frame.Pad.Size, Blocks.Wool, WoolColors.DamageOf(room.WoolSlug)).Parts);
        foreach (var chest in room.Chests ?? RoomFrames.Interior(frame, null, null, out _).Chests)
            pieces.Add(new StampInStamp(StampParts.Chest, WoolChests.Stack(chest.Facing, loadouts), new Frame(pad.ToLocal((chest.X, chest.Z))), 1));
        Placer.Place(world, record, new Stamp(pieces),
            new Placement(pad, new Height.Absolute(room.FloorY)), thing);

        if (room.Entrance is { } line)
        {
            var middle = new Frame(ColumnRect.Around([(line.X1, line.Z1), (line.X2, line.Z2)]).Centre);
            Placer.Place(world, record, StructureStamper.RedstoneLine(middle.ToLocal((line.X1, line.Z1)), middle.ToLocal((line.X2, line.Z2))),
                new Placement(middle, new Height.Local(0)), thing, below: room.Under);
        }

        return new PlacedPad(frame.Pad.CenterX, room.FloorY + 1, frame.Pad.CenterZ);
    }

}
