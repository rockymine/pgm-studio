using PgmStudio.Build.Dressing;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Sketch;
using PgmStudio.Build.Stamping;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>What an operation reads and writes: the map as read, the world and log so far, and the answers.</summary>
public sealed class BuildSite
{
    private readonly Lazy<WorldProvenance> laidGround;
    private DressingSite? dressing;

    /// <summary>The site of <paramref name="map"/> on its laid ground.</summary>
    public BuildSite(ReadMap map, BuiltTerrain terrain, Standing standing)
    {
        (Map, Terrain, Standing) = (map, terrain, standing);
        var last = Log.Steps.LastOrDefault();
        laidGround = new(() => last is null ? Log : Log.After(last));
    }

    /// <summary>The map as the reader read it.</summary>
    public ReadMap Map { get; }

    /// <summary>The ground as it was laid.</summary>
    public BuiltTerrain Terrain { get; }

    /// <summary>Where the pieces of the intent stand.</summary>
    public Standing Standing { get; }

    /// <summary>The world as it is built so far.</summary>
    public VoxelWorld World => Terrain.World;

    /// <summary>The log of every step so far.</summary>
    public WorldProvenance Log => Terrain.Record;

    /// <summary>The log as it stood when the ground was laid.</summary>
    public WorldProvenance LaidGround => laidGround.Value;

    /// <summary>The underground sections.</summary>
    public IReadOnlyList<Enclosure> Enclosures { get; init; } = [];

    /// <summary>The course a sky marker hangs at.</summary>
    public int MarkerFloor { get; init; }

    /// <summary>What the build says of its pieces.</summary>
    public List<Finding> Answers { get; } = [];

    /// <summary>The blocks that fill the doorways of the wool rooms.</summary>
    public HashSet<(int X, int Y, int Z)> WoolDoors { get; } = [];

    /// <summary>The first air course over each column a room's foundation levels.</summary>
    public Dictionary<(int X, int Z), int> Plinths { get; } = [];

    /// <summary>Where the props go, read once the ground is painted and carved; a prop placed before throws.</summary>
    public DressingSite Dressing => dressing ?? throw new InvalidOperationException("a prop is placed before the site is dressed");

    /// <summary>Opens the ground <paramref name="context"/> reads to the props.</summary>
    public void Dress(DressingContext context) => dressing = new DressingSite(World, Log, context, Map.Pieces);

    /// <summary>Lays <paramref name="stamp"/> as <paramref name="piece"/>, on the ground of <paramref name="layer"/> in <paramref name="ground"/> or the log.</summary>
    public void Place(Stamp stamp, Piece piece, string? layer = null, WorldProvenance? ground = null) =>
        Placer.Place(World, Log, stamp, piece, Terrain.Under(layer), ground);
}
