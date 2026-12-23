using fNbt;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>The blocks a builder sets one by one, read back over the world they land in, until they are committed piece by piece.</summary>
public sealed class Laying(VoxelWorld world) : IBlockSource
{
    private readonly Dictionary<BlockPlace, (int Id, int Data, PieceId Piece, string? Part, bool Colours)> _set = [];
    private readonly List<BlockPlace> _order = [];

    /// <summary>The block at x, y, z: the one set here, else the world's.</summary>
    public (int Id, int Data) GetBlock(int x, int y, int z) =>
        _set.TryGetValue((x, y, z), out var block) ? (block.Id, block.Data) : world.GetBlock(x, y, z);

    /// <summary>Sets the block at x, y, z for <paramref name="piece"/>, refusing a course outside the world as the world does.</summary>
    public void Set(PieceId piece, int x, int y, int z, int id, int data = 0, string? part = null) =>
        Put((x, y, z), (id, data & 0xF, piece, part, false));

    /// <summary>Gives the standing block at x, y, z another material for <paramref name="piece"/>; its owner stays.</summary>
    public void Colour(PieceId piece, int x, int y, int z, int id, int data = 0, string? part = null) =>
        Put((x, y, z), (id, data & 0xF, piece, part, !_set.TryGetValue((x, y, z), out var here) || here.Colours));

    private void Put(BlockPlace at, (int Id, int Data, PieceId Piece, string? Part, bool Colours) block)
    {
        if (at.Y is < 0 or >= VoxelWorld.MaxHeight) throw new ArgumentOutOfRangeException(nameof(at), at.Y, "y must be 0..255");
        if (_set.TryAdd(at, block)) _order.Add(at);
        else _set[at] = block;
    }

    /// <summary>Commits every block set so far, one step a piece, and starts empty.</summary>
    /// <param name="record">The record the steps are appended to.</param>
    /// <param name="operation">What the steps do, a <see cref="Vocabulary.BuildOperations"/> word.</param>
    /// <param name="tiles">The tile entities of the blocks set, or null for none.</param>
    /// <param name="parent">The piece the blocks' piece belongs to, or null.</param>
    public void Lay(WorldProvenance record, string operation, IEnumerable<NbtCompound>? tiles = null, PieceId? parent = null)
    {
        foreach (var piece in _order.GroupBy(at => _set[at].Piece).ToList())
            Commit.Write(world, record, operation, piece.Key, Parts(piece, colours: false), Parts(piece, colours: true), tiles, parent);
        _set.Clear();
        _order.Clear();
    }

    private List<(string? Part, IReadOnlyList<LaidBlock> Blocks)> Parts(IEnumerable<BlockPlace> blocks, bool colours) =>
        [.. blocks.Where(at => _set[at].Colours == colours).GroupBy(at => _set[at].Part)
            .Select(part => (part.Key, (IReadOnlyList<LaidBlock>)[.. part.Select(at => new LaidBlock(at.X, at.Y, at.Z, _set[at].Id, _set[at].Data))]))];
}
