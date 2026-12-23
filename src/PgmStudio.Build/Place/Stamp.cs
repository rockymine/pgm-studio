using fNbt;
using PgmStudio.Measures;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>One named piece of a stamp: blocks of its own, or another recipe set into it.</summary>
/// <param name="Name">The piece's name, which the build record carries.</param>
public abstract record StampPiece(string Name);

/// <summary>One named part of a stamp: its blocks and their tile entities, in the thing's own frame.</summary>
/// <param name="Name">The part's name, which the build record carries.</param>
/// <param name="Blocks">Every block the part lays, air included.</param>
/// <param name="Tiles">Its blocks' tile entities, each naming its own x, y, z.</param>
/// <param name="Writes">What it does where another block stands, or null for what its piece does.</param>
public sealed record StampPart(string Name, IReadOnlyList<LaidBlock> Blocks, IReadOnlyList<NbtCompound>? Tiles = null, Writes? Writes = null) : StampPiece(Name)
{
    /// <summary>A part laying <paramref name="block"/> in every one of <paramref name="cells"/>.</summary>
    public static StampPart Of(string name, IEnumerable<BlockPlace> cells, BlockState block) =>
        new(name, [.. cells.Select(cell => new LaidBlock(cell.X, cell.Y, cell.Z, block.Id, block.Data))]);

    /// <summary>The part as <paramref name="frame"/> sets it down, each block raised by <paramref name="floor"/> of its column.</summary>
    public StampPart At(Frame frame, Func<Column, int> floor) => this with
    {
        Blocks = [.. Blocks.Select(block => block.At(frame, floor))],
        Tiles = Tiles?.Select(tile =>
        {
            var moved = (NbtCompound)tile.Clone();
            var (x, y, z) = (moved.Get<NbtInt>("x")!, moved.Get<NbtInt>("y")!, moved.Get<NbtInt>("z")!);
            (x.Value, y.Value, z.Value, _, _) = new LaidBlock(x.Value, y.Value, z.Value, Minecraft.Palette.Blocks.Air, 0).At(frame, floor);
            return moved;
        }).ToList(),
    };
}

/// <summary>One block a builder set, the part it belongs to and what that part writes over.</summary>
public readonly record struct PartBlock(string Part, LaidBlock Block, Writes? Writes = null);

/// <summary>A recipe set into another: its stamp, its frame in the outer one, how high its origin lands, and its own piece.</summary>
/// <param name="Name">The piece's name, prefixing its parts' names under the outer thing.</param>
/// <param name="Inner">The recipe's stamp.</param>
/// <param name="Frame">Its frame, in the outer recipe's.</param>
/// <param name="Y">The course its origin lands on.</param>
/// <param name="Piece">The piece its parts belong to, null for the outer one.</param>
public sealed record StampInStamp(string Name, Stamp Inner, Frame Frame, int Y, PieceId? Piece = null)
    : StampPiece(Name);

/// <summary>What a recipe builds: a thing's pieces round its footprint centre, x east, z south, y 0 on the ground.</summary>
/// <param name="Parts">Its pieces, laid first to last.</param>
public sealed record Stamp(IReadOnlyList<StampPiece> Parts)
{
    /// <summary>Every part with the piece it belongs to, recipes set into it walked into this frame.</summary>
    public IEnumerable<(PieceId Piece, StampPart Part)> Walk(PieceId owner) =>
        Parts.SelectMany(piece => piece switch
        {
            StampPart part => [(owner, part)],
            StampInStamp nested => nested.Inner.Walk(nested.Piece ?? owner).Select(inner =>
                (inner.Piece, inner.Part.At(nested.Frame, _ => nested.Y) with
                    { Name = nested.Piece is null ? $"{nested.Name}/{inner.Part.Name}" : inner.Part.Name })),
            _ => throw new ArgumentOutOfRangeException(nameof(piece), piece, null),
        });

    /// <summary>The pieces set into it, each with its parent, once its frame lands as <paramref name="outer"/> over <paramref name="floor"/>.</summary>
    public IEnumerable<Piece> Children(PieceId parent, Frame outer, Func<Column, int> floor) =>
        Parts.OfType<StampInStamp>().SelectMany(nested =>
        {
            var frame = nested.Frame.Then(outer);
            var y = floor(nested.Frame.Origin) + nested.Y;
            var within = nested.Inner.Children(nested.Piece ?? parent, frame, _ => y);
            return nested.Piece is { } id ? within.Prepend(new Piece(id, new Placement(frame, new Height.Absolute(y)), parent)) : within;
        });

    /// <summary>The columns its blocks stand in, in its own frame.</summary>
    public IEnumerable<Column> Footprint =>
        Walk(default).SelectMany(owned => owned.Part.Blocks).Select(block => new Column(block.X, block.Z)).Distinct();

    /// <summary>The columns of its lowest course, in its own frame.</summary>
    public IReadOnlyList<Column> Foot
    {
        get
        {
            var blocks = Walk(default).SelectMany(owned => owned.Part.Blocks).ToList();
            var lowest = blocks.Select(block => block.Y).DefaultIfEmpty().Min();
            return [.. blocks.Where(block => block.Y == lowest).Select(block => new Column(block.X, block.Z)).Distinct()];
        }
    }

    /// <summary>The stamp of blocks set one after another, each cell under the part that set it last.</summary>
    public static Stamp Of(IEnumerable<PartBlock> blocks)
    {
        var last = new Dictionary<BlockPlace, PartBlock>();
        foreach (var set in blocks) last[(set.Block.X, set.Block.Y, set.Block.Z)] = set;
        return new Stamp([.. last.Values.GroupBy(set => (set.Part, set.Writes)).Select(part => new StampPart(part.Key.Part, [.. part.Select(set => set.Block)], Writes: part.Key.Writes))]);
    }

    /// <summary>This stamp as the one piece of another, landing on course <paramref name="y"/> of its frame.</summary>
    public Stamp As(string name, Frame frame = default, int y = 0) => new([new StampInStamp(name, this, frame, y)]);
}

/// <summary>Lays a stamp into a world at its placement, through the commit.</summary>
public static class Placer
{
    /// <summary>The first course of air over ground where the ground map names no column.</summary>
    public const int NoGround = 1;

    private static readonly BlockGroup Water = BlockGroups.Named(BlockGroups.Water)!;

    /// <summary>Whether a part that writes as <paramref name="writes"/> lays <paramref name="wanted"/> over <paramref name="stood"/>.</summary>
    public static bool Lands(BlockRead stood, LaidBlock wanted, Writes writes, Func<int, int, int, bool>? held = null) =>
        wanted.Y is >= 1 and < VoxelWorld.MaxHeight
        && (stood.IsAir || (writes == Writes.Wade && stood.Is(Water)) || (writes == Writes.Replace && held?.Invoke(wanted.X, wanted.Y, wanted.Z) != true));

    /// <summary>Lays <paramref name="stamp"/> for <paramref name="piece"/> on the ground of <paramref name="ground"/>, else of <paramref name="record"/>, and lists it.</summary>
    public static void Place(VoxelWorld world, WorldProvenance record, Stamp stamp, Placement placement,
        PieceId piece, PieceId? parent = null, IReadOnlyDictionary<Column, int>? below = null, WorldProvenance? ground = null) =>
        Place(world, record, stamp, new Piece(piece, placement, parent), below, ground);

    /// <summary>Lays <paramref name="stamp"/> where <paramref name="piece"/> stands, and lists the piece with those set into it.</summary>
    public static void Place(VoxelWorld world, WorldProvenance record, Stamp stamp, Piece piece,
        IReadOnlyDictionary<Column, int>? below = null, WorldProvenance? ground = null, Func<int, int, int, bool>? held = null)
    {
        if (Lay(world, record, stamp, piece.Placement, piece.Id, below, ground, piece.Parent, held) is not { } floor) return;
        record.List(piece);
        foreach (var child in stamp.Children(piece.Id, piece.Placement.Frame, floor)) record.List(child);
    }

    /// <summary>Lays <paramref name="stamp"/> for <paramref name="piece"/> and answers the course each column's y 0 lands on, null where nothing was laid.</summary>
    public static Func<Column, int>? Lay(VoxelWorld world, WorldProvenance record, Stamp stamp, Placement placement, PieceId piece,
        IReadOnlyDictionary<Column, int>? below = null, WorldProvenance? ground = null, PieceId? parent = null, Func<int, int, int, bool>? held = null)
    {
        var floor = FloorOf(ground ?? record, stamp, placement, below);
        var replaces = placement.Writes == Writes.Replace;
        var laid = stamp.Walk(piece).Where(owned => !replaces || owned.Part.Blocks.Any(block => block.Y >= 0) || Commit.Fits(record, piece, owned.Part.At(placement.Frame, floor).Blocks))
            .Select(owned => owned with { Part = owned.Part.At(placement.Frame, floor) })
            .Select(owned => replaces && owned.Part.Writes is null ? owned : owned with { Part = Landing(world, owned.Part, owned.Part.Writes ?? placement.Writes, held) })
            .ToList();
        if (!Commit.Fits(record, piece, laid.SelectMany(owned => owned.Part.Blocks))) return null;
        if (!replaces && laid.All(owned => owned.Part.Blocks.Count == 0)) return null;

        for (var at = 0; at < laid.Count;)
        {
            var of = laid.Skip(at).TakeWhile(owned => owned.Piece == laid[at].Piece).Select(owned => owned.Part).ToList();
            Commit.Write(world, record, BuildOperations.Place, laid[at].Piece, [.. of.Select(part => ((string?)part.Name, part.Blocks))],
                tiles: of.SelectMany(part => part.Tiles ?? []), parent: laid[at].Piece == piece ? parent : piece);
            at += of.Count;
        }
        return floor;
    }

    private static StampPart Landing(VoxelWorld world, StampPart part, Writes writes, Func<int, int, int, bool>? held) => part with
    {
        Blocks = [.. part.Blocks.Where(block => Lands(BlockRead.Of(world, block.X, block.Y, block.Z), block, writes, held))],
    };

    /// <summary>The course each column's y 0 of <paramref name="stamp"/> lands on over <paramref name="ground"/>.</summary>
    public static Func<Column, int> FloorOf(WorldProvenance ground, Stamp stamp, Placement placement, IReadOnlyDictionary<Column, int>? below = null)
    {
        int? GroundAt(Column column) =>
            HeightDifference.Ground(ground, column.X, column.Z, below?.GetValueOrDefault(column, int.MaxValue) ?? int.MaxValue)?.Standing;

        switch (placement.Height)
        {
            case Height.Absolute absolute:
                return _ => absolute.Y;
            case Height.Local local:
                return column => (GroundAt(column) ?? NoGround) + local.Difference;
            case Height.Area area:
                var highest = int.MinValue;
                foreach (var (x, z) in stamp.Walk(default).SelectMany(owned => owned.Part.Blocks).Where(block => block.Y >= 0).Select(block => (block.X, block.Z)).Distinct())
                {
                    if (GroundAt(placement.Frame.ToMap((x, z))) is { } top) highest = Math.Max(highest, top);
                }
                var level = (highest == int.MinValue ? NoGround : highest) + area.Difference;
                return _ => level;
            default:
                throw new ArgumentOutOfRangeException(nameof(placement), placement.Height, null);
        }
    }
}
