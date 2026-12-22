using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using fNbt;
using PgmStudio.Build.Dressing;
using PgmStudio.Measures;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;

namespace PgmStudio.Build.Stamping;

/// <summary>One named piece of a stamp: blocks of its own, or another recipe set into it.</summary>
/// <param name="Name">The piece's name, which its claims carry.</param>
public abstract record StampPiece(string Name);

/// <summary>One named part of a stamp: its blocks and their tile entities, in the thing's own frame.</summary>
/// <param name="Name">The part's name, which its claims carry.</param>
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

/// <summary>A recipe set into another: its stamp, its frame in the outer one, how high its origin lands, and its own thing.</summary>
/// <param name="Name">The piece's name, prefixing its parts' names under the outer thing.</param>
/// <param name="Inner">The recipe's stamp.</param>
/// <param name="Frame">Its frame, in the outer recipe's.</param>
/// <param name="Y">The course its origin lands on.</param>
/// <param name="Thing">The thing its parts are claimed for, null for the outer one.</param>
public sealed record StampInStamp(string Name, Stamp Inner, Frame Frame, int Y, PieceId? Thing = null)
    : StampPiece(Name);

/// <summary>What a recipe builds: a thing's pieces in its own frame, x east, z south, origin on its footprint centre.</summary>
/// <param name="Parts">Its pieces, laid first to last.</param>
public sealed record Stamp(IReadOnlyList<StampPiece> Parts)
{
    /// <summary>Every part with the thing it is claimed for, recipes set into it walked into this frame.</summary>
    public IEnumerable<(PieceId? Thing, StampPart Part)> Walk(PieceId? thing) =>
        Parts.SelectMany(piece => piece switch
        {
            StampPart part => [(thing, part)],
            StampInStamp nested => nested.Inner.Walk(nested.Thing ?? thing).Select(inner =>
                (inner.Thing, inner.Part.At(nested.Frame, _ => nested.Y) with
                    { Name = nested.Thing is null ? $"{nested.Name}/{inner.Part.Name}" : inner.Part.Name })),
            _ => throw new ArgumentOutOfRangeException(nameof(piece), piece, null),
        });

    /// <summary>The columns its blocks stand in, in its own frame.</summary>
    public IEnumerable<(int X, int Z)> Footprint =>
        Walk(null).SelectMany(piece => piece.Part.Blocks).Select(block => (block.X, block.Z)).Distinct();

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

/// <summary>How high a thing is placed: its height difference to the ground, or an absolute course for its frame's y 0.</summary>
[JsonConverter(typeof(HeightJson))]
public abstract record Height
{
    /// <summary>Its lowest block <paramref name="Difference"/> over the highest ground under its whole footprint.</summary>
    public sealed record Area(int Difference) : Height;

    /// <summary>Each of its columns <paramref name="Difference"/> over the ground of that column.</summary>
    public sealed record Local(int Difference) : Height;

    /// <summary>Its frame's y 0 at course <paramref name="Y"/>.</summary>
    public sealed record Absolute(int Y) : Height;

    /// <summary>Standing level on the ground.</summary>
    public static readonly Height OnGround = new Area(0);
}

/// <summary>A stored height: <c>{"over": 2}</c> for a height difference over the ground, <c>{"at": 70}</c> for an absolute course.</summary>
public sealed class HeightJson : JsonConverter<Height>
{
    /// <summary>The member naming a height difference over the ground.</summary>
    public const string Over = "over";

    /// <summary>The member naming an absolute course.</summary>
    public const string At = "at";

    /// <inheritdoc/>
    public override Height Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var node = JsonNode.Parse(ref reader) as JsonObject ?? throw new JsonException("a height is an object");
        if (node.Count != 1) throw new JsonException($"a height states one of '{Over}' or '{At}'");
        return node.Single() switch
        {
            ({ } name, { } value) when name == Over => new Height.Area(value.GetValue<int>()),
            ({ } name, { } value) when name == At => new Height.Absolute(value.GetValue<int>()),
            var (name, _) => throw new JsonException($"'{name}' is not '{Over}' or '{At}'"),
        };
    }

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, Height value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        switch (value)
        {
            case Height.Area area: writer.WriteNumber(Over, area.Difference); break;
            case Height.Absolute absolute: writer.WriteNumber(At, absolute.Y); break;
            default: throw new JsonException("a height per column is not stored");
        }
        writer.WriteEndObject();
    }
}

/// <summary>Where a thing goes: what it is, its frame on the map and its height.</summary>
/// <param name="Thing">The thing it builds, or null for one nothing claims.</param>
/// <param name="Frame">The recipe's frame on the map.</param>
/// <param name="Height">How high it stands.</param>
public sealed record Placement(PieceId? Thing, Frame Frame, Height Height);

/// <summary>Lays a stamp into a world at its placement and claims it in the build record.</summary>
public static class Placer
{
    /// <summary>The first course of air over ground where the ground map names no column.</summary>
    public const int NoGround = 1;

    /// <summary>Lay every part of <paramref name="stamp"/> at <paramref name="placement"/> over the ground <paramref name="record"/> holds under <paramref name="below"/>, and claim each part.</summary>
    public static void Place(VoxelWorld world, WorldProvenance? record, Stamp stamp, Placement placement,
        IReadOnlyDictionary<(int X, int Z), int>? below = null)
    {
        var parts = stamp.Walk(placement.Thing).ToList();
        var floor = FloorOf(parts, placement, column => record is null ? null
            : HeightDifference.GroundAt(record, column.X, column.Z, below?.GetValueOrDefault(column, int.MaxValue) ?? int.MaxValue));
        var laid = parts.Select(piece => piece.Part.At(placement.Frame, floor)).ToList();
        if (laid.Any(part => part.Blocks.Any(block => block.Y is < 0 or >= VoxelWorld.MaxHeight))) return;

        foreach (var ((thing, _), part) in parts.Zip(laid))
        {
            var courses = new Dictionary<(int X, int Z), CourseSet>();
            foreach (var block in part.Blocks)
            {
                world.SetBlock(block.X, block.Y, block.Z, block.Id, block.Data);
                courses[(block.X, block.Z)] = courses.TryGetValue((block.X, block.Z), out var held)
                    ? held.With(block.Y) : default(CourseSet).With(block.Y);
            }
            foreach (var tile in part.Tiles ?? [])
                world.AddTileEntity(tile.Get<NbtInt>("x")!.Value, tile.Get<NbtInt>("z")!.Value, tile);
            if (record is not null && thing is { } owner && world.Holding(courses) is { Count: > 0 } owned)
                record.Claim(owned.Keys, owned, owner, part.Name);
        }
    }

    private static Func<Column, int> FloorOf(IReadOnlyList<(PieceId? Thing, StampPart Part)> parts, Placement placement,
        Func<Column, int?> ground)
    {
        switch (placement.Height)
        {
            case Height.Absolute absolute:
                return _ => absolute.Y;
            case Height.Local local:
                return column => (ground(column) ?? NoGround) + local.Difference;
            case Height.Area area:
                var lowest = parts.SelectMany(piece => piece.Part.Blocks).Select(block => block.Y).DefaultIfEmpty(0).Min();
                var highest = int.MinValue;
                foreach (var (x, z) in parts.SelectMany(piece => piece.Part.Blocks).Select(block => (block.X, block.Z)).Distinct())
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
