using fNbt;
using PgmStudio.Measures;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Stamping;

/// <summary>One named piece of a stamp: blocks of its own, or another recipe set into it.</summary>
/// <param name="Name">The piece's name, which the build record carries.</param>
public abstract record StampPiece(string Name);

/// <summary>One named part of a stamp: its blocks and their tile entities, in the thing's own frame.</summary>
/// <param name="Name">The part's name, which the build record carries.</param>
/// <param name="Blocks">Every block the part lays, air included.</param>
/// <param name="Tiles">Its blocks' tile entities, each naming its own x, y, z.</param>
public sealed record StampPart(string Name, IReadOnlyList<LaidBlock> Blocks, IReadOnlyList<NbtCompound>? Tiles = null) : StampPiece(Name)
{
    /// <summary>A part laying <paramref name="block"/> in every one of <paramref name="cells"/>.</summary>
    public static StampPart Of(string name, IEnumerable<(int X, int Y, int Z)> cells, int block, int data = 0) =>
        new(name, [.. cells.Select(cell => new LaidBlock(cell.X, cell.Y, cell.Z, block, data))]);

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

/// <summary>A recipe set into another: its stamp, its frame in the outer one, how high its origin lands, and its own piece.</summary>
/// <param name="Name">The piece's name, prefixing its parts' names under the outer thing.</param>
/// <param name="Inner">The recipe's stamp.</param>
/// <param name="Frame">Its frame, in the outer recipe's.</param>
/// <param name="Y">The course its origin lands on.</param>
/// <param name="Piece">The piece its parts belong to, null for the outer one.</param>
public sealed record StampInStamp(string Name, Stamp Inner, Frame Frame, int Y, PieceId? Piece = null)
    : StampPiece(Name);

/// <summary>What a recipe builds: a thing's pieces in its own frame, x east, z south, origin on its footprint centre.</summary>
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
    public IEnumerable<(int X, int Z)> Footprint =>
        Walk(default).SelectMany(owned => owned.Part.Blocks).Select(block => (block.X, block.Z)).Distinct();

    /// <summary>The recipe <paramref name="lay"/> makes: every block it sets in a copy of a window, framed at <paramref name="origin"/>.</summary>
    /// <param name="world">The world it reads.</param>
    /// <param name="window">The inclusive columns it may touch.</param>
    /// <param name="origin">The world block its frame's origin is.</param>
    /// <param name="part">The one part's name.</param>
    /// <param name="lay">The function that builds the thing.</param>
    public static (Stamp Stamp, T Answer) Recorded<T>(VoxelWorld world, (int MinX, int MinZ, int MaxX, int MaxZ) window,
        (int X, int Y, int Z) origin, string part, Func<VoxelWorld, T> lay)
    {
        var scratch = world.Window(window.MinX, window.MinZ, window.MaxX, window.MaxZ);
        scratch.BeginRecording();
        var answer = lay(scratch);
        var blocks = new List<LaidBlock>();
        foreach (var ((x, z), courses) in scratch.EndRecordingCourses())
            foreach (var y in courses.Courses())
            {
                var (id, data) = scratch.GetBlock(x, y, z);
                blocks.Add(new LaidBlock(x, y, z, id, data));
            }
        var tiles = scratch.Chunks.Values.SelectMany(chunk => chunk.TileEntities).ToList();
        var laid = new StampPart(part, blocks, tiles.Count > 0 ? tiles : null);
        return (new Stamp([laid.At(new Frame((origin.X, origin.Z)).Inverse(), _ => -origin.Y)]), answer);
    }
}

/// <summary>Lays a stamp into a world at its placement, through the commit.</summary>
public static class Placer
{
    /// <summary>The first course of air over ground where the ground map names no column.</summary>
    public const int NoGround = 1;

    /// <summary>Lays <paramref name="stamp"/> for <paramref name="piece"/> on the ground of <paramref name="ground"/>, else of <paramref name="record"/>, and lists it.</summary>
    public static void Place(VoxelWorld world, WorldProvenance record, Stamp stamp, Placement placement,
        PieceId piece, PieceId? parent = null, IReadOnlyDictionary<(int X, int Z), int>? below = null, WorldProvenance? ground = null) =>
        Place(world, record, stamp, new Piece(piece, placement, parent), below, ground);

    /// <summary>Lays <paramref name="stamp"/> where <paramref name="piece"/> stands, and lists the piece with those set into it.</summary>
    public static void Place(VoxelWorld world, WorldProvenance record, Stamp stamp, Piece piece,
        IReadOnlyDictionary<(int X, int Z), int>? below = null, WorldProvenance? ground = null)
    {
        if (Lay(world, record, stamp, piece.Placement, piece.Id, below, ground) is not { } floor) return;
        record.List(piece);
        foreach (var child in stamp.Children(piece.Id, piece.Placement.Frame, floor)) record.List(child);
    }

    /// <summary>Lays <paramref name="stamp"/> for <paramref name="piece"/> and answers the course each column's y 0 lands on, null where nothing was laid.</summary>
    public static Func<Column, int>? Lay(VoxelWorld world, WorldProvenance record, Stamp stamp, Placement placement, PieceId piece,
        IReadOnlyDictionary<(int X, int Z), int>? below = null, WorldProvenance? ground = null)
    {
        var parts = stamp.Walk(piece).ToList();
        var floor = FloorOf(parts, placement, column =>
            HeightDifference.GroundAt(ground ?? record, column.X, column.Z, below?.GetValueOrDefault(column, int.MaxValue) ?? int.MaxValue));
        var laid = parts.Select(owned => owned with { Part = owned.Part.At(placement.Frame, floor) }).ToList();
        if (!Commit.Fits(record, piece, laid.SelectMany(owned => owned.Part.Blocks))) return null;

        for (var at = 0; at < laid.Count;)
        {
            var of = laid.Skip(at).TakeWhile(owned => owned.Piece == laid[at].Piece).Select(owned => owned.Part).ToList();
            Commit.Write(world, record, BuildOperations.Place, laid[at].Piece, [.. of.Select(part => ((string?)part.Name, part.Blocks))],
                tiles: of.SelectMany(part => part.Tiles ?? []));
            at += of.Count;
        }
        return floor;
    }

    private static Func<Column, int> FloorOf(IReadOnlyList<(PieceId Piece, StampPart Part)> parts, Placement placement,
        Func<Column, int?> ground)
    {
        switch (placement.Height)
        {
            case Height.Absolute absolute:
                return _ => absolute.Y;
            case Height.Local local:
                return column => (ground(column) ?? NoGround) + local.Difference;
            case Height.Area area:
                var lowest = parts.SelectMany(owned => owned.Part.Blocks).Select(block => block.Y).DefaultIfEmpty(0).Min();
                var highest = int.MinValue;
                foreach (var (x, z) in parts.SelectMany(owned => owned.Part.Blocks).Select(block => (block.X, block.Z)).Distinct())
                {
                    if (ground(placement.Frame.ToMap((x, z))) is { } top) highest = Math.Max(highest, top);
                }
                var level = (highest == int.MinValue ? NoGround : highest) + area.Difference - lowest;
                return _ => level;
            default:
                throw new ArgumentOutOfRangeException(nameof(placement), placement.Height, null);
        }
    }
}
