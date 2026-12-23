using PgmStudio.Build.Brushes;
using PgmStudio.Build.Change;
using PgmStudio.Build.Dressing;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Overlay;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Painting;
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
        Each<EnclosureSettings>(PieceKinds.Enclosure, BuildStages.GamePieces, BuildOperations.Place, GroundOperations.Rim),
        Placed<Intent.WoolIntent>(PieceKinds.WoolRoom, BuildStages.GamePieces, RoomOperations.WoolRoom),
        Placed<WoolSpawnSettings>(PieceKinds.WoolSpawn, BuildStages.GamePieces, (site, piece, _) => RoomOperations.Pad(site, piece)),
        Placed<Intent.SpawnIntent>(PieceKinds.Spawn, BuildStages.GamePieces, RoomOperations.Spawn),
        Placed<PadSettings>(PieceKinds.SpawnPoint, BuildStages.GamePieces, (site, piece, _) => RoomOperations.Pad(site, piece)),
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
        Whole<MapPaint>(PieceKinds.Paint, BuildStages.Paint, BuildOperations.Paint, PaintOperations.Themes),
        Laid<CarveSpec>(PieceKinds.Carve, BuildStages.Caves, BuildOperations.Change),
        Laid<CaveDressing>(PieceKinds.CaveDressing, BuildStages.Caves, BuildOperations.Change),
        Each<StackedWater>(PieceKinds.Fluid, BuildStages.Fluids, BuildOperations.Lay, (site, piece, water) => FluidOperations.StackWater(site.Dressing, piece, water)),
        Dressed<FluidProp>(PieceKinds.Fluid, BuildStages.Fluids, BuildOperations.Lay, FluidOperations.Fluid),
        Covering<StrokeProp>(PieceKinds.Stroke, StrokeOverlay.Of),
        Together<HouseProp>(PieceKinds.House, BuildStages.Populate, BuildOperations.Place, HouseOperations.House),
        Dressed<ChestProp>(PieceKinds.Chest, BuildStages.Populate, BuildOperations.Place, PropOperations.Chest),
        Dressed<BoulderProp>(PieceKinds.Boulder, BuildStages.Populate, BuildOperations.Place, PropOperations.Boulder),
        Dressed<TreeProp>(PieceKinds.Tree, BuildStages.Populate, BuildOperations.Place, TreeOperations.Tree),
        Dressed<SchematicProp>(PieceKinds.Schematic, BuildStages.Populate, BuildOperations.Place, PropOperations.Schematic),
        Covering<FloraProp>(PieceKinds.Flora, FloraOverlay.Of),
        Dressed<CloudProp>(PieceKinds.Cloud, BuildStages.Populate, BuildOperations.Place, PropOperations.Cloud),
        Overlaid<MapPaint>(PieceKinds.Snow, SnowOverlay.Of),
        Laid<Intent.ObserverIntent>(PieceKinds.Observer, BuildStages.Populate),
        Whole<MapPaint>(PieceKinds.Soil, BuildStages.Populate, BuildOperations.Change, (site, _) =>
        {
            if (SoilOperations.Soil(site.World, site.Log) is { } turned) site.Answers.Add(turned);
        }),
        Whole<BiomeField>(PieceKinds.Biome, BuildStages.Populate, BuildOperations.Paint, PaintOperations.Biome),
    ];

    private static OperationRow OfGround(string word) => new(word, BuildStages.Ground, word switch
    {
        PieceKinds.Modifier => BuildOperations.Change,
        PieceKinds.Fix => BuildOperations.Solve,
        _ => BuildOperations.Lay,
    }, typeof(BuildGround), LayGround);

    private static void LayGround(BuildSite site, IReadOnlyList<Piece> pieces) => GroundOperations.Ground(site, (BuildGround)pieces[0].Settings!);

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

    private static OperationRow Dressed<T>(string word, string stage, string operation, Action<DressingSite, PropCopies<T>> run) where T : PlacedProp =>
        Together<T>(word, stage, operation, (site, copies) => run(site.Dressing, copies));

    private static OperationRow Together<T>(string word, string stage, string operation, Action<BuildSite, PropCopies<T>> run) where T : PlacedProp =>
        new(word, stage, operation, typeof(T), (site, pieces) => run(site, new PropCopies<T>((T)pieces[0].Settings!, pieces)));
}
