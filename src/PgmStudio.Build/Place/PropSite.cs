using PgmStudio.Build.Dressing;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>One copy of a prop at its place, before a block of it is laid.</summary>
/// <param name="Prop">The prop as its document states it.</param>
/// <param name="Ready">What its recipe built and where.</param>
public sealed record PropSite(PlacedProp Prop, ReadyPiece Ready)
{
    /// <summary>The course its frame lands on.</summary>
    public int Course => ((Height.Absolute)Ready.Piece.Placement.Height).Y;

    /// <summary>Every block of it inside the world, where it lands, with its part.</summary>
    public IReadOnlyList<PartBlock> Wanted { get; } =
    [
        .. Ready.Stamp.Walk(Ready.Piece.Id).SelectMany(owned => owned.Part.Blocks.Select(block => new PartBlock(owned.Part.Name,
            block.At(Ready.Piece.Placement.Frame, _ => ((Height.Absolute)Ready.Piece.Placement.Height).Y), owned.Part.Writes))).Where(at => at.Block.Y is >= 1 and < VoxelWorld.MaxHeight),
    ];

    /// <summary>The columns under its lowest course.</summary>
    public IReadOnlyList<Column> Foot { get; } = [.. Ready.Stamp.Foot.Select(cell => Ready.Piece.Placement.Frame.ToMap(cell))];

    /// <summary>What stands at the place of each wanted block, in their order.</summary>
    public IReadOnlyList<BlockRead> Stood(IBlockSource world) => BlockRead.Among(world, Wanted.Select(at => new BlockPlace(at.Block.X, at.Block.Y, at.Block.Z)), _ => true);

    /// <summary>Whether the placer lays a wanted block over what stood there.</summary>
    public bool Lands(PartBlock at, BlockRead stood, Func<int, int, int, bool> held) => Placer.Lands(stood, at.Block, at.Writes ?? Ready.Piece.Placement.Writes, held);
}
