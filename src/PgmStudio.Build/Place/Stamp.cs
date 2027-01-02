using PgmStudio.Build.Masks;
using fNbt;
using PgmStudio.Build.Paint;
using PgmStudio.Measures;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Place;

/// <summary>One named piece of a stamp: blocks of its own, or another recipe set into it.</summary>
/// <param name="Name">The piece's name, which the build record carries.</param>
public abstract record StampPiece(string Name);

/// <summary>One named part of a stamp: its blocks and their tile entities, in the piece's own frame.</summary>
/// <param name="Name">The part's name, which the build record carries.</param>
/// <param name="Blocks">Every block the part lays, air included.</param>
/// <param name="Tiles">Its blocks' tile entities, each naming its own x, y, z.</param>
public sealed record StampPart(string Name, IReadOnlyList<LaidBlock> Blocks, IReadOnlyList<NbtCompound>? Tiles = null) : StampPiece(Name)
{
    /// <summary>The armour stands it stands, as entities in the piece's own frame.</summary>
    public IReadOnlyList<NbtCompound>? Figures { get; init; }

    /// <summary>What each block needs where it lands, in place of what its piece states; one without is left out.</summary>
    public IReadOnlyList<Mask> Masks { get; init; } = [];

    /// <summary>A part laying <paramref name="block"/> in every one of <paramref name="cells"/>.</summary>
    public static StampPart Of(string name, IEnumerable<BlockPlace> cells, BlockState block) =>
        new(name, [.. cells.Select(cell => new LaidBlock(cell.X, cell.Y, cell.Z, block.Id, block.Data))]);

    /// <summary>The part as <paramref name="frame"/> sets it down, each block raised by <paramref name="floor"/> of its column.</summary>
    public StampPart At(Frame frame, Func<Column, int> floor) => this with
    {
        Blocks = [.. Blocks.Select(block => block.At(frame, floor))],
        Masks = [.. Masks.Select(mask => mask.Turned(frame.Turn))],
        Tiles = Tiles?.Select(tile =>
        {
            var moved = (NbtCompound)tile.Clone();
            var (x, y, z) = (moved.Get<NbtInt>("x")!, moved.Get<NbtInt>("y")!, moved.Get<NbtInt>("z")!);
            (x.Value, y.Value, z.Value, _, _) = new LaidBlock(x.Value, y.Value, z.Value, Minecraft.Palette.Blocks.Air, 0).At(frame, floor);
            BlockTiles.Turn(moved, frame.Turn);
            return moved;
        }).ToList(),
        Figures = Figures?.Select(figure => StandEntities.At(figure, frame, floor)).ToList(),
    };
}

/// <summary>One block a builder set, and the part it belongs to.</summary>
public readonly record struct PartBlock(string Part, LaidBlock Block);

/// <summary>A recipe set into another: its stamp, its frame in the outer one, how high its origin lands, and its own piece.</summary>
/// <param name="Name">The piece's name, prefixing its parts' names under the outer piece.</param>
/// <param name="Inner">The recipe's stamp.</param>
/// <param name="Frame">Its frame, in the outer recipe's.</param>
/// <param name="Y">The course its origin lands on.</param>
/// <param name="Piece">The piece its parts belong to, null for the outer one.</param>
public sealed record StampInStamp(string Name, Stamp Inner, Frame Frame, int Y, PieceId? Piece = null)
    : StampPiece(Name);

/// <summary>What a recipe builds: a piece's parts round its footprint centre, x east, z south, y 0 on the ground.</summary>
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

    /// <summary>Whether it stands figures and no block.</summary>
    public bool FiguresOnly
    {
        get
        {
            var parts = Walk(default).Select(owned => owned.Part).ToList();
            return parts.All(part => part.Blocks.Count == 0) && parts.Any(part => part.Figures is { Count: > 0 });
        }
    }

    /// <summary>The columns its blocks stand in, in its own frame.</summary>
    public IEnumerable<Column> Footprint =>
        Walk(default).SelectMany(owned => owned.Part.Blocks).Select(block => new Column(block.X, block.Z)).Distinct();

    /// <summary>The columns of its lowest course, in its own frame.</summary>
    public IReadOnlyList<Column> Foot
    {
        get
        {
            if (FiguresOnly) return [.. Walk(default).SelectMany(owned => owned.Part.Figures ?? []).Select(StandEntities.ColumnOf).Distinct()];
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
        return new Stamp([.. last.Values.GroupBy(set => set.Part).Select(part => new StampPart(part.Key, [.. part.Select(set => set.Block)]))]);
    }

    /// <summary>This stamp as the one piece of another, landing on course <paramref name="y"/> of its frame.</summary>
    public Stamp As(string name, Frame frame = default, int y = 0) => new([new StampInStamp(name, this, frame, y)]);
}

/// <summary>Lays a stamp into a world at its placement, through the commit.</summary>
public static class Placer
{
    /// <summary>The first course of air over ground where the ground map names no column.</summary>
    public const int NoGround = 1;

    private static readonly IReadOnlyList<Mask> IntoAir = [new BlockMask([(Blocks.Air, null)])];
    private static readonly IReadOnlyList<Mask> IntoAirAndFluid =
        [new BlockMask([(Blocks.Air, null), .. BlockGroups.Named(BlockGroups.Water)!.Blocks, .. BlockGroups.Named(BlockGroups.Lava)!.Blocks])];

    /// <summary>The blocks of a part set down that land for a piece that <paramref name="writes"/>.</summary>
    public static IEnumerable<LaidBlock> Landing(StampPart part, Writes writes, MaskSurroundings around)
    {
        var masks = part.Masks.Count > 0 ? part.Masks : Into(writes);
        return masks.Count == 0 ? part.Blocks : part.Blocks.Where(block =>
            Lands(new MaskPosition((block.X, block.Z), around.SampleOf(block.X, block.Z), block.Y, Around: around).At(block.Y), masks));
    }

    /// <summary>What a piece that <paramref name="writes"/> asks of a block it lands on.</summary>
    public static IReadOnlyList<Mask> Into(Writes writes) => writes switch { Writes.Yield => IntoAir, Writes.Wade => IntoAirAndFluid, _ => [] };

    /// <summary>Whether a block lands at a position <paramref name="masks"/> are asked at.</summary>
    public static bool Lands(in MaskPosition at, IReadOnlyList<Mask> masks) => at.Y is >= 1 and < VoxelWorld.MaxHeight && Mask.AllHold(masks, in at);

    /// <summary>Lays <paramref name="stamp"/> for <paramref name="piece"/> on the ground of <paramref name="ground"/>, else of <paramref name="record"/>, and lists it.</summary>
    public static void Place(VoxelWorld world, WorldProvenance record, Stamp stamp, Placement placement,
        PieceId piece, PieceId? parent = null, IReadOnlyDictionary<Column, int>? below = null, WorldProvenance? ground = null) =>
        Place(world, record, stamp, new Piece(piece, placement, parent), below, ground);

    /// <summary>Lays <paramref name="stamp"/> where <paramref name="piece"/> stands, and lists the piece with those set into it.</summary>
    public static void Place(VoxelWorld world, WorldProvenance record, Stamp stamp, Piece piece,
        IReadOnlyDictionary<Column, int>? below = null, WorldProvenance? ground = null, string operation = BuildOperations.Place, MaskSurroundings? around = null)
    {
        if (Lay(world, record, stamp, piece.Placement, piece.Id, below, ground, piece.Parent, operation, around) is not { } floor) return;
        record.List(piece);
        foreach (var child in stamp.Children(piece.Id, piece.Placement.Frame, floor)) record.List(child);
    }

    /// <summary>Lays <paramref name="stamp"/> for <paramref name="piece"/> and answers the course each column's y 0 lands on, null where nothing was laid.</summary>
    /// <param name="world">The world it is laid in.</param>
    /// <param name="record">The record its steps are appended to.</param>
    /// <param name="stamp">What is laid.</param>
    /// <param name="placement">Where it stands.</param>
    /// <param name="piece">The piece its own parts belong to.</param>
    /// <param name="below">The course each column's ground lies under, or null.</param>
    /// <param name="ground">The record it stands on, or null for <paramref name="record"/>.</param>
    /// <param name="parent">The piece it belongs to, or null.</param>
    /// <param name="operation">What its steps do, a <see cref="BuildOperations"/> word.</param>
    /// <param name="around">What its masks look at, or null for the world alone.</param>
    public static Func<Column, int>? Lay(VoxelWorld world, WorldProvenance record, Stamp stamp, Placement placement, PieceId piece,
        IReadOnlyDictionary<Column, int>? below = null, WorldProvenance? ground = null, PieceId? parent = null,
        string operation = BuildOperations.Place, MaskSurroundings? around = null)
    {
        var floor = FloorOf(ground ?? record, stamp, placement, below);
        var replaces = placement.Writes == Writes.Replace;
        var laid = stamp.Walk(piece).Where(owned => !replaces || owned.Part.Blocks.Any(block => block.Y >= 0) || Commit.Fits(record, piece, owned.Part.At(placement.Frame, floor).Blocks))
            .Select(owned => owned with { Part = owned.Part.At(placement.Frame, floor) })
            .ToList();
        if (replaces && !Commit.Fits(record, piece, laid.SelectMany(owned => owned.Part.Blocks))) return null;
        var steps = record.Steps.Count;

        for (var at = 0; at < laid.Count;)
        {
            var of = laid.Skip(at).TakeWhile(owned => owned.Piece == laid[at].Piece).Select(owned => owned.Part).ToList();
            var tiles = of.SelectMany(part => part.Tiles ?? []);
            var figures = of.SelectMany(part => part.Figures ?? []);
            var holder = laid[at].Piece == piece ? parent : piece;
            if (!replaces || of.Any(part => part.Masks.Count > 0)) LayMasked(world, record, operation, laid[at].Piece, of, placement.Writes, around, tiles, figures, holder);
            else Commit.Write(world, record, operation, laid[at].Piece, [.. of.Select(part => ((string?)part.Name, part.Blocks))], tiles: tiles, parent: holder, figures: figures);
            at += of.Count;
        }
        return replaces || record.Steps.Count > steps || stamp.FiguresOnly ? floor : null;
    }

    private static void LayMasked(VoxelWorld world, WorldProvenance record, string operation, PieceId piece, IReadOnlyList<StampPart> parts, Writes writes,
        MaskSurroundings? around, IEnumerable<NbtCompound> tiles, IEnumerable<NbtCompound> figures, PieceId? parent)
    {
        var laying = new Laying(world);
        around = around is null ? new MaskSurroundings(laying, (x, z) => new Column(x, z), Record: record) : around with { World = laying };
        foreach (var part in parts)
            foreach (var (x, y, z, id, data) in Landing(part, writes, around))
            {
                laying.Set(piece, x, y, z, id, data, part.Name);
            }
        var steps = record.Steps.Count;
        laying.Lay(record, operation, tiles, parent);
        if (record.Steps.Count > steps || parts.All(part => part.Blocks.Count == 0))
            foreach (var figure in figures) world.AddEntity(figure);
    }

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
                var parts = stamp.Walk(default).Select(owned => owned.Part).ToList();
                var standing = parts.SelectMany(part => part.Figures ?? []).Select(StandEntities.ColumnOf).Select(column => (column.X, column.Z));
                foreach (var (x, z) in parts.SelectMany(part => part.Blocks).Where(block => block.Y >= 0).Select(block => (block.X, block.Z)).Concat(standing).Distinct())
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
