using PgmStudio.Build.Dressing;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Painting;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>What the placing of props reads about the world: what it places, what it may not touch, and how the map is mirrored.</summary>
/// <param name="SurfaceTop">The first air Y above each column.</param>
/// <param name="Props">What the author placed, in the order placed.</param>
/// <param name="KeptClearAt">What keeps a cell clear of every prop, or null.</param>
/// <param name="Symmetry">How the map is mirrored, placing and turning each prop's images.</param>
/// <param name="IsGoalGround">A goal's ground grown by its clearance, kept free of cover.</param>
/// <param name="IsGoalClearance">A goal's ground and standoff, declining a placed prop (<c>OB19</c>).</param>
/// <param name="SurfaceByLayer">Each layer's surface tops, where a prop naming the layer seats.</param>
/// <param name="Waypoints">The points a route is traced between.</param>
/// <param name="CliffAngleAt">The angle a cell's theme calls a face, by layer and cell.</param>
/// <param name="StackWater">The modifier stack's water, laid ahead of every prop.</param>
/// <param name="Held">Whether a block at a course is one no prop writes over.</param>
/// <param name="DrawnPieces">The sketch's pieces, whose claims hold no ground for spacing.</param>
/// <param name="Regions">The columns of each <see cref="PlayRegions"/> word, read by the criteria.</param>
public sealed record DressingContext(
    IReadOnlyDictionary<Column, int> SurfaceTop,
    IReadOnlyList<PlacedProp> Props,
    Func<int, int, KeepOut?> KeptClearAt,
    Fold Symmetry,
    Func<int, int, bool>? IsGoalGround = null,
    Func<int, int, bool>? IsGoalClearance = null,
    IReadOnlyDictionary<string, IReadOnlyDictionary<Column, int>>? SurfaceByLayer = null,
    IReadOnlyList<Column>? Waypoints = null,
    Func<string?, int, int, int>? CliffAngleAt = null,
    StackedWater? StackWater = null,
    Func<int, int, int, bool>? Held = null,
    IReadOnlySet<PieceId>? DrawnPieces = null,
    IReadOnlyDictionary<string, Columns>? Regions = null)
{
    public DressingContext(IReadOnlyDictionary<Column, int> surfaceTop, IReadOnlyList<PlacedProp> props)
        : this(surfaceTop, props, (_, _) => null, Fold.None) { }

    /// <summary>What the props of a map read of its painted and carved ground.</summary>
    public static DressingContext Of(BuildSite site)
    {
        var (terrain, options, intent) = (site.Terrain, site.Map.Options, site.Map.Intent);
        var regions = DressingScope.Regions(site.Standing, options.Shells, options.KeepClear, site.Enclosures, terrain.SurfaceTop.Keys, site.Ground);
        return new DressingContext(terrain.Ground, options.Props, DressingScope.KeptClearAt(site.Log, terrain.Ground, intent, regions), site.Map.Fold,
            DressingScope.GoalGroundAt(regions), DressingScope.GoalClearanceAt(regions), terrain.SurfaceByLayer, DressingScope.WaypointsOf(intent),
            (layer, x, z) => Materials.CliffAngle(options.Paint.Over(layer, x, z).Theme.Surface.Material),
            options.StackWater, site.Held, site.Ground.DrawnPieceIds, regions);
    }

    /// <summary>The surface a prop rests on: its layer's, or the whole board's where it names none.</summary>
    public IReadOnlyDictionary<Column, int> GroundFor(PlacedProp prop) =>
        prop.Layer is { Length: > 0 } layer
            ? SurfaceByLayer?.GetValueOrDefault(layer) ?? Empty
            : SurfaceTop;

    /// <summary>Those of <paramref name="cells"/> whose keep-out, or null for none, <paramref name="open"/> lets pass.</summary>
    public CellsMask Where(IEnumerable<Column> cells, Func<KeepOut?, bool> open) =>
        new(cells.Where(cell => open(KeptClearAt(cell.X, cell.Z))).ToHashSet());

    private static readonly IReadOnlyDictionary<Column, int> Empty =
        new Dictionary<Column, int>();

    /// <summary>Whether a prop names a layer without ground.</summary>
    public bool Strands(PlacedProp prop) =>
        prop.Layer is { Length: > 0 } layer && SurfaceByLayer?.ContainsKey(layer) != true;

    /// <summary>Whether anything keeps the cell clear.</summary>
    public bool IsKeptClear(int x, int z) => KeptClearAt(x, z) is not null;

    /// <summary>Whether a fluid may carve, fill and shore the cell.</summary>
    public bool OpenToFluid(int x, int z) => KeptClearAt(x, z) is null or KeepOut.Beside;

    /// <summary>Whether tall cover may stand on a cell; a goal's ground takes none.</summary>
    public bool AllowsCover(int x, int z) => IsGoalGround is null || !IsGoalGround(x, z);

    /// <summary>Whether a prop may rest on a cell; a goal's clearance takes none.</summary>
    public bool AllowsProp(int x, int z) => IsGoalClearance is null || !IsGoalClearance(x, z);

    /// <summary>The ways between the waypoints, or null on ground without any.</summary>
    public WayThrough? Ways() => Waypoints is { Count: > 1 } points ? WayThrough.Of(SurfaceTop, points) : null;

    /// <summary>How steep the ground is at a cell and where its theme calls it a face; null without a theme.</summary>
    public (int Degrees, int Cliff)? Incline(PlacedProp prop, int x, int z)
    {
        if (CliffAngleAt is null) return null;
        var ground = GroundFor(prop);
        return ground.Count == 0 ? null
            : (Geom.Algorithms.SurfaceGradient.Degrees(ground, x, z), CliffAngleAt(prop.Layer, x, z));
    }
}

/// <summary>One block of a prop that did not land, with the block the prop wanted and the block that stood there.</summary>
/// <param name="Owner">The prop image that wanted the block.</param>
/// <param name="X">The block's x.</param>
/// <param name="Y">The block's course.</param>
/// <param name="Z">The block's z.</param>
/// <param name="Wanted">The block id the prop states there.</param>
/// <param name="Stood">The block id that stood there when the prop was placed.</param>
public sealed record PropClip(PieceId Owner, int X, int Y, int Z, int Wanted, int Stood);

/// <summary>What one dressing pass placed and declined, counted per orbit image, with what it placed read from the build record.</summary>
public readonly record struct DressingPlacement(
    int Plants = 0, int Boulders = 0, int Trees = 0, int PathCells = 0, int FluidCells = 0, int Houses = 0,
    int Chests = 0, int Clouds = 0, int Objects = 0,
    IReadOnlyList<PieceId>? Owners = null, IReadOnlyList<Finding>? Declined = null,
    IReadOnlyList<string>? Builders = null,
    IReadOnlyList<string>? Makers = null, IReadOnlyList<PropStamp>? Stamped = null, WorldProvenance? Record = null,
    IReadOnlyList<PropClip>? Clipped = null)
{
    /// <summary>Every block of a prop that did not land.</summary>
    public IReadOnlyList<PropClip> Clips => Clipped ?? [];

    /// <summary>Every building and boulder placed, with every block of each.</summary>
    public IReadOnlyList<PropStamp> WholeStamps => Stamped ?? [];

    /// <summary>Every tree placed, with the blocks it owns.</summary>
    public IReadOnlyList<TreeOutline> TreeOutlines =>
        Record is not { } record || Owners is not { } owners ? []
        : [.. owners.Where(owner => owner.Kind == PieceKinds.Tree).Select(tree => new TreeOutline(tree,
            [.. record.BlocksOf(tree).OrderBy(column => column.Key.X).ThenBy(column => column.Key.Z)
                .SelectMany(column => column.Value.Courses().Select(y => (column.Key.X, y, column.Key.Z)))]))
            .Where(tree => tree.Blocks.Count > 0)];

    /// <summary>Who built the copied trees that stand.</summary>
    public IReadOnlyList<string> TreeBuilders => Builders ?? [];

    /// <summary>Who built the other stated recipes that stand.</summary>
    public IReadOnlyList<string> ObjectBuilders => Makers ?? [];

    /// <summary>Everything placed, each with the columns it owns.</summary>
    public IReadOnlyList<(PieceId Piece, IReadOnlyList<Column> Cells)> Placements =>
        Record is { } record && Owners is { } owners ? record.ColumnsOf(owners) : [];

    /// <summary>What the placing says of its props, declined ones and complaints alike.</summary>
    public IReadOnlyList<Finding> Declines => Declined ?? [];

    /// <summary>The columns of each building placed.</summary>
    public IEnumerable<(PieceId Piece, IReadOnlyList<Column> Cells)> Structures =>
        Placements.Where(placed => placed.Piece.Built);
}
