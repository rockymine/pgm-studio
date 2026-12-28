using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Fluids;
using PgmStudio.Build.Recipes.Caves;
using PgmStudio.Build.Recipes.Enclosures;
using PgmStudio.Build.Recipes.Markers;
using PgmStudio.Build.Recipes.ControlPoints;
using PgmStudio.Build.Recipes.Cores;
using PgmStudio.Build.Recipes.Destroyables;
using PgmStudio.Build.Recipes.FlagPosts;
using PgmStudio.Build.Recipes.RedstoneLines;
using PgmStudio.Build.Recipes.IronCubes;
using PgmStudio.Build.Recipes.WoolMonuments;
using PgmStudio.Build.Recipes.Pads;
using PgmStudio.Build.Recipes.Chests;
using PgmStudio.Build.Recipes.WoolSpawns;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Brushes;
using PgmStudio.Build.Change;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Overlay;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Builder;

/// <summary>When and how one kind of piece is built.</summary>
/// <param name="Word">The kind, a <see cref="PieceKinds"/> word.</param>
/// <param name="Stage">The stage it is built in, a <see cref="BuildStages"/> word.</param>
/// <param name="Operation">What building it does, a <see cref="BuildOperations"/> word.</param>
/// <param name="Settings">The type of statement it builds.</param>
/// <param name="Run">Builds one statement with its copies on the site.</param>
public sealed record OperationRow(string Word, string Stage, string Operation, Type Settings, Action<BuildSite, IReadOnlyList<Piece>> Run);

/// <summary>Which operation builds which piece, one row a piece word and type of statement.</summary>
public static class OperationTable
{
    /// <summary>The rows of every word the piece list holds.</summary>
    public static readonly IReadOnlyList<OperationRow> Rows =
    [
        .. PieceKinds.All.Select(OfGround),
        Laid<EnclosureSettings>(PieceKinds.Enclosure, BuildStages.GamePieces),
        Laid<RoomSettings>(PieceKinds.House, BuildStages.GamePieces),
        Laid<WoolSpawnSettings>(PieceKinds.WoolSpawn, BuildStages.GamePieces),
        Laid<PadSettings>(PieceKinds.SpawnPoint, BuildStages.GamePieces),
        Laid<WoolMonumentSettings>(PieceKinds.WoolMonument, BuildStages.GamePieces),
        Laid<Intent.WallStructure>(PieceKinds.Wall, BuildStages.GamePieces),
        Laid<CubeSettings>(PieceKinds.IronCube, BuildStages.GamePieces),
        Laid<ChestSettings>(PieceKinds.Chest, BuildStages.GamePieces),
        Laid<LineSettings>(PieceKinds.RedstoneLine, BuildStages.GamePieces),
        Laid<Intent.BuildIntent>(PieceKinds.Outline, BuildStages.GamePieces),
        Laid<DestroyableSettings>(PieceKinds.Destroyable, BuildStages.GamePieces),
        Laid<CoreSettings>(PieceKinds.Core, BuildStages.GamePieces),
        Laid<ControlPointSettings>(PieceKinds.ControlPoint, BuildStages.GamePieces),
        Laid<BannerSettings>(PieceKinds.FlagPost, BuildStages.GamePieces),
        Laid<MarkerSettings>(PieceKinds.Marker, BuildStages.GamePieces),
        Laid<PadSettings>(PieceKinds.Spawner, BuildStages.GamePieces),
        Laid<Intent.ScoreBoxIntent>(PieceKinds.ScoreBox, BuildStages.GamePieces),
        new(PieceKinds.Paint, BuildStages.Paint, BuildOperations.Paint, typeof(MapPaint), PaintOperations.Themes),
        Laid<CarveSpec>(PieceKinds.Carve, BuildStages.Caves, BuildOperations.Change),
        Laid<CaveDressing>(PieceKinds.CaveDressing, BuildStages.Caves, BuildOperations.Change),
        Laid<StackedWater>(PieceKinds.Fluid, BuildStages.Fluids, BuildOperations.Lay),
        Laid<FluidProp>(PieceKinds.Fluid, BuildStages.Fluids, BuildOperations.Lay),
        new(PieceKinds.Paint, BuildStages.Fluids, BuildOperations.Paint, typeof(PaintRules), PaintOperations.Rules),
        new(PieceKinds.Path, BuildStages.Fluids, BuildOperations.Paint, typeof(PaintRules), PaintOperations.Rules),
        Laid<HouseProp>(PieceKinds.House, BuildStages.Populate),
        Laid<BoulderProp>(PieceKinds.Boulder, BuildStages.Populate),
        Laid<TreeProp>(PieceKinds.Tree, BuildStages.Populate),
        .. StatedRecipes.Labels.Select(StatedRecipes.KindOf).Distinct().Select(word => Laid<RecipeProp>(word, BuildStages.Populate)),
        Laid<ChestProp>(PieceKinds.Chest, BuildStages.Populate),
        new(PieceKinds.Flora, BuildStages.Populate, BuildOperations.Overlay, typeof(PaintRules), Growing.Rules),
        Covering<FloraProp>(PieceKinds.Flora, FloraOverlay.Of),
        Laid<CloudProp>(PieceKinds.Cloud, BuildStages.Populate),
        Overlaid<MapPaint>(PieceKinds.Snow, SnowOverlay.Of),
        Laid<Intent.ObserverIntent>(PieceKinds.Observer, BuildStages.Populate),
        Laid<Intent.BuildIntent>(PieceKinds.ZoneWater, BuildStages.Populate),
        new(PieceKinds.Soil, BuildStages.Populate, BuildOperations.Change, typeof(MapPaint), (site, _) => SoilOperations.Soil(site)),
        new(PieceKinds.Biome, BuildStages.Populate, BuildOperations.Paint, typeof(BiomeField), PaintOperations.Biome),
    ];

    /// <summary>The stage a piece is built in: the one its statement names, else its row's.</summary>
    public static string StageOf(Piece piece) => piece.Settings is PaintRules rules ? rules.Stage : Of(piece).Stage;

    private static OperationRow OfGround(string word) => new(word, BuildStages.Ground, word switch
    {
        PieceKinds.Modifier => BuildOperations.Change,
        PieceKinds.Fix => BuildOperations.Solve,
        _ => BuildOperations.Lay,
    }, typeof(GroundSettings), (site, _) => GroundOperations.Ground(site));

    private static readonly ILookup<string, OperationRow> ByWord = Rows.ToLookup(row => row.Word);

    /// <summary>The row that builds a piece; a piece without one throws.</summary>
    public static OperationRow Of(Piece piece) => ByWord[piece.Id.Kind].SingleOrDefault(row => row.Settings.IsInstanceOfType(piece.Settings))
        ?? throw new ArgumentException($"no operation builds {piece.Id} from {piece.Settings?.GetType().Name ?? "no settings"}", nameof(piece));

    private static OperationRow Laid<T>(string word, string stage, string operation = BuildOperations.Place) =>
        new(word, stage, operation, typeof(T), (site, pieces) => RecipeOperations.Lay(site, pieces, operation));

    private static OperationRow Overlaid<T>(string word, Func<BuildSite, IReadOnlyList<Piece>, IEnumerable<GroundCover>> covers) =>
        new(word, BuildStages.Populate, BuildOperations.Overlay, typeof(T), (site, pieces) =>
        {
            foreach (var cover in covers(site, pieces)) OverlayOperations.Lay(site, cover);
        });

    private static OperationRow Covering<T>(string word, Func<PlacedSoFar, PropCopies<T>, IEnumerable<GroundCover>> covers) where T : PlacedProp =>
        Overlaid<T>(word, (site, pieces) => covers(site.Placed, new PropCopies<T>((T)pieces[0].Settings!, pieces)));
}
