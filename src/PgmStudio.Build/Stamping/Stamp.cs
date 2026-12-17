using fNbt;
using PgmStudio.Build.Dressing;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;

namespace PgmStudio.Build.Stamping;

/// <summary>One named part of a stamp: its blocks and their tile entities, in the thing's own frame.</summary>
/// <param name="Name">The part's name, which its claims carry.</param>
/// <param name="Blocks">Every block the part lays, air included.</param>
/// <param name="Tiles">Its blocks' tile entities, each naming its own x, y, z.</param>
public sealed record StampPart(string Name, IReadOnlyList<LaidBlock> Blocks, IReadOnlyList<NbtCompound>? Tiles = null)
{
    /// <summary>A part laying <paramref name="block"/> in every one of <paramref name="cells"/>.</summary>
    public static StampPart Of(string name, IEnumerable<(int X, int Y, int Z)> cells, int block, int data = 0) =>
        new(name, [.. cells.Select(cell => new LaidBlock(cell.X, cell.Y, cell.Z, block, data))]);
}

/// <summary>What a recipe builds: a thing's parts in its own frame, x east, z south, origin on its footprint centre.</summary>
/// <param name="Parts">Its parts, laid first to last.</param>
public sealed record Stamp(IReadOnlyList<StampPart> Parts)
{
    /// <summary>The columns its blocks stand in, in its own frame.</summary>
    public IEnumerable<(int X, int Z)> Footprint =>
        Parts.SelectMany(part => part.Blocks).Select(block => (block.X, block.Z)).Distinct();
}

/// <summary>How high a thing is placed: its height difference to the ground, or an absolute course for its frame's y 0.</summary>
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

/// <summary>Where a thing goes: what it is, how it is claimed, its anchor column, its height and its turn.</summary>
/// <param name="Thing">The thing it builds, or null for one nothing claims.</param>
/// <param name="Pass">The pass its columns are claimed as.</param>
/// <param name="X">The column its frame's origin lands on, x.</param>
/// <param name="Z">The same column's z.</param>
/// <param name="Height">How high it stands.</param>
/// <param name="Turn">How its frame is turned about the origin.</param>
public sealed record Placement(StampId? Thing, ProvenancePass Pass, int X, int Z, Height Height, BoxTurn Turn = BoxTurn.None);

/// <summary>Lays a stamp into a world at its placement and claims it in the build record.</summary>
public static class Placer
{
    /// <summary>The first course of air over ground where the ground map names no column.</summary>
    public const int NoGround = 1;

    /// <summary>Lay every part of <paramref name="stamp"/> at <paramref name="placement"/> over <paramref name="ground"/>'s first air courses, and claim each part.</summary>
    public static void Place(VoxelWorld world, WorldProvenance? record, Stamp stamp, Placement placement,
        IReadOnlyDictionary<(int X, int Z), int>? ground = null)
    {
        var floor = FloorOf(stamp, placement, ground);
        var laid = stamp.Parts.Select(part => part.Blocks.Select(block => Laid(block, placement, floor)).ToList()).ToList();
        if (laid.Any(blocks => blocks.Any(block => block.Y < 0 || block.Y >= VoxelWorld.MaxHeight))) return;

        for (var index = 0; index < stamp.Parts.Count; index++)
        {
            var part = stamp.Parts[index];
            var courses = new Dictionary<(int X, int Z), CourseSet>();
            foreach (var block in laid[index])
            {
                world.SetBlock(block.X, block.Y, block.Z, block.Id, block.Data);
                courses[(block.X, block.Z)] = courses.TryGetValue((block.X, block.Z), out var held)
                    ? held.With(block.Y) : default(CourseSet).With(block.Y);
            }
            foreach (var tile in part.Tiles ?? [])
            {
                var at = Laid(new LaidBlock(tile.Get<NbtInt>("x")!.Value, tile.Get<NbtInt>("y")!.Value,
                    tile.Get<NbtInt>("z")!.Value, Blocks.Air, 0), placement, floor);
                var placed = (NbtCompound)tile.Clone();
                placed.Get<NbtInt>("x")!.Value = at.X;
                placed.Get<NbtInt>("y")!.Value = at.Y;
                placed.Get<NbtInt>("z")!.Value = at.Z;
                world.AddTileEntity(at.X, at.Z, placed);
            }
            if (record is not null && courses.Count > 0 && placement.Thing is { } owner)
                record.Claim(courses.Keys, courses, placement.Pass, owner, part.Name);
        }
    }

    private static LaidBlock Laid(LaidBlock block, Placement placement, Func<(int X, int Z), int> floor)
    {
        var (dx, dz) = placement.Turn.Direction(block.X, block.Z);
        var (x, z) = (placement.X + dx, placement.Z + dz);
        var data = placement.Turn == BoxTurn.None ? block.Data
            : BlockGeometry.Turned(block.Id, block.Data, (ax, az) => placement.Turn.Direction(ax, az));
        return new LaidBlock(x, floor((x, z)) + block.Y, z, block.Id, data);
    }

    private static Func<(int X, int Z), int> FloorOf(Stamp stamp, Placement placement,
        IReadOnlyDictionary<(int X, int Z), int>? ground)
    {
        switch (placement.Height)
        {
            case Height.Absolute absolute:
                return _ => absolute.Y;
            case Height.Local local:
                return column => (ground?.GetValueOrDefault(column, NoGround) ?? NoGround) + local.Difference;
            case Height.Area area:
                var lowest = stamp.Parts.SelectMany(part => part.Blocks).Select(block => block.Y).DefaultIfEmpty(0).Min();
                var highest = int.MinValue;
                foreach (var (x, z) in stamp.Footprint)
                {
                    var (dx, dz) = placement.Turn.Direction(x, z);
                    if (ground is not null && ground.TryGetValue((placement.X + dx, placement.Z + dz), out var top))
                        highest = Math.Max(highest, top);
                }
                var level = (highest == int.MinValue ? NoGround : highest) + area.Difference - lowest;
                return _ => level;
            default:
                throw new ArgumentOutOfRangeException(nameof(placement), placement.Height, null);
        }
    }
}
