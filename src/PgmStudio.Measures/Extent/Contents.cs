using fNbt;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>A block where another piece keeps clear.</summary>
/// <param name="At">Its place.</param>
/// <param name="Piece">The piece that laid it.</param>
public readonly record struct ForeignBlock(BlockPlace At, PieceId Piece);

/// <summary>What chests and rooms hold, what a piece lacks, which step laid most blocks, and how many groups a part has.</summary>
public static class Contents
{
    /// <summary>Every entity the world holds, chunk by chunk.</summary>
    public static IReadOnlyList<NbtCompound> Figures(VoxelWorld world) => [.. world.Chunks.Values.SelectMany(chunk => chunk.Entities)];

    /// <summary>Every tile entity the world holds.</summary>
    public static IReadOnlyList<NbtCompound> Tiles(VoxelWorld world) => [.. world.Chunks.Values.SelectMany(chunk => chunk.TileEntities)];

    /// <summary>Every chest of the world with its item stacks, west to east.</summary>
    public static IReadOnlyList<(BlockPlace At, int Stacks)> Chests(VoxelWorld world) =>
    [
        .. Tiles(world).Where(tile => tile.Get<NbtString>("id")?.Value == "Chest")
            .Select(tile => (At: (X: tile.Get<NbtInt>("x")!.Value, Y: tile.Get<NbtInt>("y")!.Value, Z: tile.Get<NbtInt>("z")!.Value),
                Stacks: tile.Get<NbtList>("Items")?.Count ?? 0))
            .OrderBy(chest => chest.At.X).ThenBy(chest => chest.At.Z),
    ];

    /// <summary>Every block in the cells <paramref name="piece"/> keeps clear of a piece that may not stand there, in order.</summary>
    public static IReadOnlyList<ForeignBlock> Foreign(WorldProvenance record, PieceId piece) =>
    [
        .. record.KeptClearBy(piece).OrderBy(column => column.Key)
            .SelectMany(column => column.Value.Courses(), (column, y) => new BlockPlace(column.Key.X, y, column.Key.Z))
            .Select(at => (At: at, Held: record.BlockAt(at.X, at.Y, at.Z)))
            .Where(block => block.Held is { } held && held.Piece != piece && !held.Laid.MayStandInside && record.Listed(held.Piece)?.Parent != piece)
            .Select(block => new ForeignBlock(block.At, block.Held!.Value.Piece)),
    ];

    /// <summary>The blocks <paramref name="piece"/> states that the world does not hold as stated, in the piece's order.</summary>
    public static IReadOnlyList<BlockPlace> Missing(VoxelWorld world, StatedPiece piece) =>
        [.. piece.Blocks.Where(block => world.GetBlock(block.X, block.Y, block.Z) != (block.Id, block.Data)).Select(block => new BlockPlace(block.X, block.Y, block.Z))];

    /// <summary>The build step that laid most of <paramref name="blocks"/> with the first of its blocks, or null where none is recorded.</summary>
    public static (string Step, BlockPlace Block)? LaidMost(WorldProvenance record, IEnumerable<BlockPlace> blocks) =>
        MostOf(blocks.Select(block => (record.BlockAt(block.X, block.Y, block.Z)?.Laid.Name, block)));

    private static (string Step, BlockPlace Block)? MostOf(IEnumerable<(string? Step, BlockPlace Block)> blocks) =>
        blocks.Where(laid => laid.Step is not null).GroupBy(laid => laid.Step!)
            .OrderByDescending(group => group.Count()).ThenBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => ((string, BlockPlace)?)(group.Key, group.First().Block)).FirstOrDefault();

    /// <summary>How many separate groups a part of the subject forms, or null for a subject off the ground's extent.</summary>
    public static int? Parts(Space space, Subject subject, string part)
    {
        var ground = space.Once("ground extent", () => Columns.Of(space.Record.Every.Where(entry => entry.Held.Piece.OfTheGround).Select(entry => (Column)entry.Cell)).Bounds);
        return subject.BlocksIn(space.Record).Keys.Any(cell => ground.Contains(cell.X, cell.Z))
            ? Columns.Of(space.Record.BlocksOf(subject.OnePiece(), part).Keys).Components().Count : null;
    }
}
