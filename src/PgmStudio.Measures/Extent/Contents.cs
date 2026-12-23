using fNbt;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>What the chests and the rooms of a map hold, and how many separate groups a part has.</summary>
public static class Contents
{
    /// <summary>Every chest of the world with its item stacks, west to east.</summary>
    public static IReadOnlyList<((int X, int Y, int Z) At, int Stacks)> Chests(VoxelWorld world) =>
    [
        .. world.Chunks.Values.SelectMany(chunk => chunk.TileEntities).Where(tile => tile.Get<NbtString>("id")?.Value == "Chest")
            .Select(tile => (At: (X: tile.Get<NbtInt>("x")!.Value, Y: tile.Get<NbtInt>("y")!.Value, Z: tile.Get<NbtInt>("z")!.Value),
                Stacks: tile.Get<NbtList>("Items")?.Count ?? 0))
            .OrderBy(chest => chest.At.X).ThenBy(chest => chest.At.Z),
    ];

    /// <summary>Every block in the cells <paramref name="piece"/> keeps clear of a piece that may not stand there, in order.</summary>
    public static IReadOnlyList<((int X, int Y, int Z) At, PieceId Piece)> Foreign(WorldProvenance record, PieceId piece) =>
    [
        .. record.KeptClearBy(piece).OrderBy(column => column.Key)
            .SelectMany(column => column.Value.Courses(), (column, y) => (At: (column.Key.X, y, column.Key.Z), Held: record.BlockAt(column.Key.X, y, column.Key.Z)))
            .Where(block => block.Held is { } held && held.Piece != piece && !held.Laid.MayStandInside && record.Listed(held.Piece)?.Parent != piece)
            .Select(block => (block.At, block.Held!.Value.Piece)),
    ];

    /// <summary>How many separate groups a part of the subject forms, or null for a subject off the ground's extent.</summary>
    public static int? Parts(Space space, Subject subject, string part)
    {
        var ground = space.Once("ground extent", () => Columns.Of(space.Record.Every.Where(entry => entry.Held.Piece.OfTheGround).Select(entry => (Column)entry.Cell)).Bounds);
        return subject.BlocksIn(space.Record).Keys.Any(cell => ground.Contains(cell.X, cell.Z))
            ? Columns.Of(space.Record.BlocksOf(subject.Thing(), part).Keys.Select(cell => (Column)cell)).Components().Count : null;
    }
}
