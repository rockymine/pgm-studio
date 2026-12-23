using PgmStudio.Build.Builder;
using PgmStudio.Build.Dressing;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Sketch;
using PgmStudio.Build.Stamping;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>What an operation reads and writes: the map as read, the world and log so far, and the answers.</summary>
public sealed class BuildSite
{
    private readonly Lazy<WorldProvenance> laidGround;
    private readonly Lazy<Func<int, int, int, bool>> held;
    private readonly Lazy<Columns> protectedGround;
    private DressingSite? dressing;
    private int staged;

    /// <summary>The site of <paramref name="map"/> on <paramref name="terrain"/>, laid already or by the ground stage.</summary>
    public BuildSite(ReadMap map, BuiltTerrain terrain, Standing standing)
    {
        (Map, Terrain, Standing) = (map, terrain, standing);
        Answers = [.. map.Answers];
        staged = Answers.Count;
        laidGround = new(() => Log.Steps.LastOrDefault(step => step.Stage == BuildStages.Ground) is { } last ? Log.After(last) : Log);
        held = new(HeldCourses);
        protectedGround = new(() => (map.Intent.Wools ?? []).SelectMany(standing.ProtectionOf).Concat(map.Intent.Spawns.SelectMany(standing.ProtectionOf)).Ground());
    }

    /// <summary>The map as the reader read it.</summary>
    public ReadMap Map { get; }

    /// <summary>The ground a sketch states, with its things and enclosures.</summary>
    public BuildGround Ground => Map.Ground;

    /// <summary>The world the ground is laid into, its surfaces and its log.</summary>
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
    public IReadOnlyList<Enclosure> Enclosures => Ground.Enclosures;

    /// <summary>The ground of every spawn and wool room no player may edit.</summary>
    public Columns Protected => protectedGround.Value;

    /// <summary>The course a sky marker hangs at.</summary>
    public int MarkerFloor { get; init; }

    /// <summary>What reading the map said, then what the build says of its pieces.</summary>
    public List<Finding> Answers { get; }

    /// <summary>The first air course over each column a room's foundation levels.</summary>
    public Dictionary<Column, int> Plinths { get; } = [];

    /// <summary>The floor course of each room.</summary>
    public Dictionary<PieceId, int> RoomFloors { get; } = [];

    /// <summary>Where the props go, read when the first of them is placed.</summary>
    public DressingSite Dressing => dressing ??= new DressingSite(World, Log, DressingContext.Of(this));

    /// <summary>Opens the ground <paramref name="context"/> reads to the props.</summary>
    public void Dress(DressingContext context) => dressing = new DressingSite(World, Log, context);

    /// <summary>Marks everything the build said since the last stage as found in <paramref name="stage"/>.</summary>
    public void Close(string stage)
    {
        for (; staged < Answers.Count; staged++) Answers[staged] = Answers[staged] with { Stage = stage };
        if (dressing is null) return;
        for (var index = 0; index < dressing.Answers.Count; index++)
            if (dressing.Answers[index].Stage is null) dressing.Answers[index] = dressing.Answers[index] with { Stage = stage };
    }

    /// <summary>Whether a game piece or a thing holds a course, read once the game pieces stand.</summary>
    public bool Held(int x, int y, int z) => held.Value(x, y, z);

    /// <summary>What the masks of a piece look at here.</summary>
    public MaskSurroundings Around => new(World, Map.Fold.Canonical, at => Protected.Contains(at.X, at.Z) || Held(at.X, at.Y, at.Z));

    /// <summary>Lays <paramref name="stamp"/> as <paramref name="piece"/>, on the ground of <paramref name="layer"/> in <paramref name="ground"/> or the log.</summary>
    public void Place(Stamp stamp, Piece piece, string? layer = null, WorldProvenance? ground = null) => Place(new ReadyPiece(stamp, piece, layer, ground));

    /// <summary>Lays what the recipe of <paramref name="piece"/> builds here, or says that its parent is not built.</summary>
    /// <param name="piece">The piece.</param>
    /// <param name="operation">What its steps do, a <see cref="BuildOperations"/> word.</param>
    public void Lay(Piece piece, string operation = BuildOperations.Place)
    {
        if (piece.Parent is { } parent && Log.Listed(parent) is null)
        {
            Answers.Add(new Finding(ExportRules.WithoutItsParent, $"{piece.Id} belongs to {parent}, and neither is built", Severity.Decline,
                Subjects: [$"{piece.Id}", $"{parent}"]));
            return;
        }
        if (Read(piece) is { } ready) Place(ready, operation);
    }

    /// <summary>What the recipe of <paramref name="piece"/> builds where its site puts it, or null where the site gives it no place.</summary>
    public ReadyPiece? Read(Piece piece)
    {
        var recipe = RecipeCatalogue.Of(piece.Id.Kind);
        if ((recipe.Reads is { } reads ? reads(this, piece) : new SiteReading(piece.Settings!)) is not { } read) return null;
        return new ReadyPiece(read.Built ?? RecipeCatalogue.Build(piece, read.Settings), piece with { Placement = read.At ?? piece.Placement }, (read.Settings as IOnLayer)?.Layer, read.Ground);
    }

    /// <summary>Lays a piece as it was read.</summary>
    /// <param name="ready">The piece.</param>
    /// <param name="operation">What its steps do, a <see cref="BuildOperations"/> word.</param>
    public void Place(ReadyPiece ready, string operation = BuildOperations.Place) =>
        Placer.Place(World, Log, ready.Stamp, ready.Piece, Terrain.Under(ready.Layer), ready.Ground, operation, Around);

    private Func<int, int, int, bool> HeldCourses()
    {
        var courses = new Dictionary<Column, List<(int Floor, int Top)>>();
        void Hold(Column cell, int floor, int top)
        {
            if (!courses.TryGetValue(cell, out var spans)) courses[cell] = spans = [];
            spans.Add((floor, top));
        }
        foreach (var step in Log.Steps.Where(DressingScope.Stamps))
            foreach (var cell in step.Columns)
                Hold(cell, step.CoursesAt(cell).Lowest, step.CoursesAt(cell).Highest + 1);
        foreach (var ((_, x, z), spans) in TerrainBuilder.SpansOf(Ground.Columns, Ground.ThingLayers))
            foreach (var (floor, top) in spans) Hold((x, z), floor, top);
        return (x, y, z) => courses.TryGetValue((x, z), out var spans) && spans.Any(span => y >= span.Floor && y < span.Top);
    }
}

/// <summary>A piece that is built and has its place, before a block of it is laid.</summary>
/// <param name="Stamp">What its recipe built.</param>
/// <param name="Piece">The piece at the height its site gives it.</param>
/// <param name="Layer">The layer, or null.</param>
/// <param name="Ground">The log its ground is read in, or null.</param>
public sealed record ReadyPiece(Stamp Stamp, Piece Piece, string? Layer = null, WorldProvenance? Ground = null);
