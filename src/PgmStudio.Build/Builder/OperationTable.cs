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
        Copied<StackedWater>(PieceKinds.Fluid, BuildStages.Fluids, BuildOperations.Lay, FluidOperations.Fluid),
        Copied<FluidProp>(PieceKinds.Fluid, BuildStages.Fluids, BuildOperations.Lay, FluidOperations.Fluid),
        new(PieceKinds.Paint, BuildStages.Fluids, BuildOperations.Paint, typeof(PaintRules), PaintOperations.Rules),
        new(PieceKinds.Path, BuildStages.Fluids, BuildOperations.Paint, typeof(PaintRules), PaintOperations.Rules),
        Together<HouseProp>(PieceKinds.House, BuildStages.Populate, BuildOperations.Place, HouseOperations.House),
        Seated<ChestProp>(PieceKinds.Chest),
        Seated<BoulderProp>(PieceKinds.Boulder),
        Seated<TreeProp>(PieceKinds.Tree),
        .. StatedRecipes.Labels.Select(StatedRecipes.KindOf).Distinct().Select(Seated<RecipeProp>),
        Covering<FloraProp>(PieceKinds.Flora, FloraOverlay.Of),
        Seated<CloudProp>(PieceKinds.Cloud),
        Overlaid<MapPaint>(PieceKinds.Snow, SnowOverlay.Of),
        Laid<Intent.ObserverIntent>(PieceKinds.Observer, BuildStages.Populate),
        Laid<Intent.BuildIntent>(PieceKinds.ZoneWater, BuildStages.Populate),
        Whole<MapPaint>(PieceKinds.Soil, BuildStages.Populate, BuildOperations.Change, (site, _) =>
        {
            if (SoilOperations.Soil(site.World, site.Log) is { } turned) site.Answers.Add(turned);
        }),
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
        Each<T>(word, stage, operation, (site, piece, _) => site.Lay(piece, operation));

    private static OperationRow Placed<T>(string word, string stage, Action<BuildSite, Piece, T> run) => Each(word, stage, BuildOperations.Place, run);

    private static OperationRow Each<T>(string word, string stage, string operation, Action<BuildSite, Piece, T> run) =>
        new(word, stage, operation, typeof(T), (site, pieces) =>
        {
            foreach (var piece in pieces) run(site, piece, (T)piece.Settings!);
        });

    private static OperationRow Whole<T>(string word, string stage, string operation, Action<BuildSite, T> run) =>
        new(word, stage, operation, typeof(T), (site, pieces) => run(site, (T)pieces[0].Settings!));

    private static OperationRow Overlaid<T>(string word, Func<BuildSite, IReadOnlyList<Piece>, IEnumerable<GroundCover>> covers) =>
        new(word, BuildStages.Populate, BuildOperations.Overlay, typeof(T), (site, pieces) =>
        {
            foreach (var cover in covers(site, pieces)) OverlayOperations.Lay(site, cover);
        });

    private static OperationRow Covering<T>(string word, Func<DressingSite, PropCopies<T>, IEnumerable<GroundCover>> covers) where T : PlacedProp =>
        Overlaid<T>(word, (site, pieces) => covers(site.Dressing, new PropCopies<T>((T)pieces[0].Settings!, pieces)));

    private static OperationRow Copied<T>(string word, string stage, string operation, Action<BuildSite, IReadOnlyList<Piece>> run) => new(word, stage, operation, typeof(T), run);

    private static OperationRow Seated<T>(string word) where T : PlacedProp =>
        Together<T>(word, BuildStages.Populate, BuildOperations.Place, PropOperations.Lay);

    private static OperationRow Together<T>(string word, string stage, string operation, Action<BuildSite, PropCopies<T>> run) where T : PlacedProp =>
        new(word, stage, operation, typeof(T), (site, pieces) => run(site, new PropCopies<T>((T)pieces[0].Settings!, pieces)));
}
