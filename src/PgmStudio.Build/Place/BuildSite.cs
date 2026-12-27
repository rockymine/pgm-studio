using PgmStudio.Measures;
using PgmStudio.Build.Builder;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Lay;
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

    /// <summary>The site of <paramref name="map"/> in <paramref name="world"/>, built up to where <paramref name="log"/> ends.</summary>
    public BuildSite(ReadMap map, VoxelWorld world, WorldProvenance log, Standing standing)
    {
        (Map, World, Log, Standing) = (map, world, log, standing);
        Terrain = new BuiltTerrain(world, log, new Dictionary<Column, int>(), NoLayers, NoLayers);
        Answers = [.. map.Answers];
        staged = Answers.Count;
        laidGround = new(() => Log.Steps.LastOrDefault(step => step.Stage == BuildStages.Ground) is { } last ? Log.After(last) : Log);
        held = new(HeldCourses);
        protectedGround = new(() => (map.Intent.Wools ?? []).SelectMany(standing.ProtectionOf).Concat(map.Intent.Spawns.SelectMany(standing.ProtectionOf)).Ground());
    }

    /// <summary>The map as the reader read it.</summary>
    public ReadMap Map { get; }

    /// <summary>The ground a sketch states, with its pieces and enclosures.</summary>
    public BuildGround Ground => Map.Ground;

    /// <summary>The surfaces of the ground as the ground stage left it, none before it.</summary>
    public BuiltTerrain Terrain { get; internal set; }

    private static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<Column, int>> NoLayers = new Dictionary<string, IReadOnlyDictionary<Column, int>>();

    /// <summary>The biome the paint rules give each column that has one of its own.</summary>
    public Dictionary<Column, byte> RuledBiomes { get; } = [];

    /// <summary>The paint rules that state a biome, in the order they ran.</summary>
    public List<PaintRule> BiomeRules { get; } = [];

    /// <summary>The columns those rules found ground in.</summary>
    public HashSet<Column> BiomeGround { get; } = [];

    /// <summary>Where the pieces of the intent stand.</summary>
    public Standing Standing { get; }

    /// <summary>The world as it is built so far.</summary>
    public VoxelWorld World { get; }

    /// <summary>The log of every step so far.</summary>
    public WorldProvenance Log { get; }

    /// <summary>The log as it stood when the ground was laid.</summary>
    public WorldProvenance LaidGround => laidGround.Value;

    /// <summary>The underground sections.</summary>
    public IReadOnlyList<Enclosure> Enclosures => Ground.Enclosures;

    /// <summary>The ground of every spawn and wool room no player may edit.</summary>
    public Columns Protected => protectedGround.Value;

    /// <summary>The course a sky marker hangs at.</summary>
    public int MarkerFloor => Math.Clamp(Math.Max(Standing.MaxHeight ?? 0, Standing.MeasuredCeiling ?? 0) + BuildCeiling.MarkerOver, 0, VoxelWorld.MaxHeight - MarkerSeat.Size);

    /// <summary>What reading the map said, then what the build says of its pieces.</summary>
    public List<Finding> Answers { get; }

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

    /// <summary>Whether a game piece or a drawn piece holds a course, read once the game pieces stand.</summary>
    public bool Held(int x, int y, int z) => held.Value(x, y, z);

    /// <summary>What the masks of a piece look at here.</summary>
    public MaskSurroundings Around => new(World, Map.Fold.Canonical, at => Protected.Contains(at.X, at.Z) || Held(at.X, at.Y, at.Z), Log, PlacesOf, Stands);

    /// <summary>Which columns hold what a word names, by <see cref="PiecePlaces.Stands"/>.</summary>
    public Func<Column, (bool Holds, PieceId? Piece)> Stands(string named, IReadOnlyList<string>? parts, CourseSet seen)
    {
        var regions = Array.IndexOf(PlayRegions.All, named) >= 0
            ? DressingScope.Regions(Standing, Map.Options.Shells, Map.Options.KeepClear, Enclosures, Terrain.SurfaceTop.Keys, Ground,
                DressingScope.Over(Log, Terrain.Ground, PieceKinds.Object))
            : null;
        return PiecePlaces.Stands(Log, World, regions, Enclosures, Map.Options.StackWater, named, parts, seen);
    }

    /// <summary>The blocks an id names, by <see cref="PiecePlaces.Of"/>.</summary>
    public IReadOnlyDictionary<Column, CourseSet> PlacesOf(string id, IReadOnlyList<string>? parts = null) =>
        PiecePlaces.Of(Log, Enclosures, Map.Options.StackWater, id, parts);

    /// <summary>The pieces of the house stated under <paramref name="id"/>, its copies included.</summary>
    public IEnumerable<Piece> Houses(string id) => Map.Pieces.Where(piece => piece.Settings is HouseProp && piece.Id.Unit == id);

    /// <summary>A house's blocks, by <see cref="PiecePlaces.OwnedBy"/>.</summary>
    public IReadOnlyDictionary<Column, CourseSet> OwnedBy(PieceId house, IReadOnlyList<string>? parts) => PiecePlaces.OwnedBy(Log, house, parts);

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
        var recipe = RecipeCatalogue.Of(piece);
        if ((recipe.Reads is { } reads ? reads(this, piece) : new SiteReading(piece.Settings!)) is not { } read) return null;
        return new ReadyPiece(read.Built ?? RecipeCatalogue.Build(piece, read.Settings), piece with { Placement = read.At ?? piece.Placement }, (read.Settings as IOnLayer)?.Layer, read.Ground, read.Settings);
    }

    /// <summary>Lays a piece as it was read, in steps of <paramref name="operation"/>.</summary>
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
        foreach (var ((_, x, z), spans) in TerrainBuilder.SpansOf(Ground.Columns, Ground.PieceLayers))
            foreach (var (floor, top) in spans) Hold((x, z), floor, top);
        return (x, y, z) => courses.TryGetValue((x, z), out var spans) && spans.Any(span => y >= span.Floor && y < span.Top);
    }
}

/// <summary>A piece that is built and has its place, before a block of it is laid.</summary>
/// <param name="Stamp">What its recipe built.</param>
/// <param name="Piece">The piece at the height its site gives it.</param>
/// <param name="Layer">The layer, or null.</param>
/// <param name="Ground">The log its ground is read in, or null.</param>
/// <param name="Settings">What it was built from, or null where nobody read its site.</param>
public sealed record ReadyPiece(Stamp Stamp, Piece Piece, string? Layer = null, WorldProvenance? Ground = null, object? Settings = null);
