using PgmStudio.Build.Dressing;
using PgmStudio.Build.Paint;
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

    private readonly List<StampPart> parts = SetDown(Ready);

    /// <summary>Every block of it inside the world, where it lands, with its part.</summary>
    public IReadOnlyList<PartBlock> Wanted { get; } =
        [.. SetDown(Ready).SelectMany(part => part.Blocks.Select(block => new PartBlock(part.Name, block))).Where(at => at.Block.Y is >= 1 and < VoxelWorld.MaxHeight)];

    /// <summary>The columns under its lowest course.</summary>
    public IReadOnlyList<Column> Foot { get; } = [.. Ready.Stamp.Foot.Select(cell => Ready.Piece.Placement.Frame.ToMap(cell))];

    /// <summary>What stands at the place of each wanted block, in their order.</summary>
    public IReadOnlyList<BlockRead> Stood(IBlockSource world) => BlockRead.Among(world, Wanted.Select(at => new BlockPlace(at.Block.X, at.Block.Y, at.Block.Z)), _ => true);

    /// <summary>The places its blocks land in, asked before one of them is laid.</summary>
    public IReadOnlySet<BlockPlace> Lands(MaskSurroundings around) => parts.SelectMany(part => Placer.Landing(part, Ready.Piece.Placement.Writes, around))
        .Select(block => new BlockPlace(block.X, block.Y, block.Z)).ToHashSet();

    private static List<StampPart> SetDown(ReadyPiece ready) =>
        [.. ready.Stamp.Walk(ready.Piece.Id).Select(owned => owned.Part.At(ready.Piece.Placement.Frame, _ => ((Height.Absolute)ready.Piece.Placement.Height).Y))];
}
