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
        Placed<WoolMonumentSettings>(PieceKinds.WoolMonument, BuildStages.GamePieces, (site, piece, _) => RoomOperations.Monument(site, piece)),
        Placed<Intent.WallStructure>(PieceKinds.Wall, BuildStages.GamePieces, StructureOperations.Wall),
        Placed<CubeSettings>(PieceKinds.IronCube, BuildStages.GamePieces, (site, piece, cube) => site.Lay(piece, cube.Layer, site.LaidGround)),
        Placed<ChestSettings>(PieceKinds.Chest, BuildStages.GamePieces, (site, piece, chest) => site.Lay(piece, chest.Layer)),
        Placed<LineSettings>(PieceKinds.RedstoneLine, BuildStages.GamePieces, (site, piece, line) => site.Lay(piece, line.Layer)),
        Placed<Intent.BuildIntent>(PieceKinds.Outline, BuildStages.GamePieces, StructureOperations.Outline),
        Placed<Intent.DestroyableIntent>(PieceKinds.Destroyable, BuildStages.GamePieces, GoalOperations.Destroyable),
        Placed<Intent.CoreIntent>(PieceKinds.Core, BuildStages.GamePieces, GoalOperations.Core),
        Placed<Intent.ControlPointIntent>(PieceKinds.ControlPoint, BuildStages.GamePieces, GoalOperations.ControlPoint),
        Placed<BannerSettings>(PieceKinds.FlagPost, BuildStages.GamePieces, (site, piece, banner) => site.Lay(piece, banner.Layer)),
        Placed<MarkerSettings>(PieceKinds.Marker, BuildStages.GamePieces, GoalOperations.Marker),
        Placed<PadSettings>(PieceKinds.Spawner, BuildStages.GamePieces, (site, piece, _) => site.Lay(piece)),
        Placed<Intent.ScoreBoxIntent>(PieceKinds.ScoreBox, BuildStages.GamePieces, StructureOperations.ScoreBox),
        Whole<MapPaint>(PieceKinds.Paint, BuildStages.Paint, BuildOperations.Paint, PaintOperations.Themes),
        Each<CarveSpec>(PieceKinds.Carve, BuildStages.Caves, BuildOperations.Change, CarveOperations.Carve),
        Each<StackedWater>(PieceKinds.Fluid, BuildStages.Fluids, BuildOperations.Lay, (site, piece, water) => FluidOperations.StackWater(site.Dressing, piece, water)),
        Dressed<FluidProp>(PieceKinds.Fluid, BuildStages.Fluids, BuildOperations.Lay, FluidOperations.Fluid),
        Dressed<StrokeProp>(PieceKinds.Stroke, BuildStages.Populate, BuildOperations.Overlay, StrokeOperations.Stroke),
        Dressed<HouseProp>(PieceKinds.House, BuildStages.Populate, BuildOperations.Place, HouseOperations.House),
        Dressed<ChestProp>(PieceKinds.Chest, BuildStages.Populate, BuildOperations.Place, PropOperations.Chest),
        Dressed<BoulderProp>(PieceKinds.Boulder, BuildStages.Populate, BuildOperations.Place, PropOperations.Boulder),
        Dressed<TreeProp>(PieceKinds.Tree, BuildStages.Populate, BuildOperations.Place, TreeOperations.Tree),
        Dressed<SchematicProp>(PieceKinds.Schematic, BuildStages.Populate, BuildOperations.Place, PropOperations.Schematic),
        Dressed<FloraProp>(PieceKinds.Flora, BuildStages.Populate, BuildOperations.Overlay, FloraOperations.Flora),
        Dressed<CloudProp>(PieceKinds.Cloud, BuildStages.Populate, BuildOperations.Place, PropOperations.Cloud),
        Whole<MapPaint>(PieceKinds.Snow, BuildStages.Populate, BuildOperations.Overlay, SnowOperations.Snow),
        Placed<Intent.ObserverIntent>(PieceKinds.Observer, BuildStages.Populate, StructureOperations.Observer),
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

    private static OperationRow Placed<T>(string word, string stage, Action<BuildSite, Piece, T> run) => Each(word, stage, BuildOperations.Place, run);

    private static OperationRow Each<T>(string word, string stage, string operation, Action<BuildSite, Piece, T> run) =>
        new(word, stage, operation, typeof(T), (site, pieces) =>
        {
            foreach (var piece in pieces) run(site, piece, (T)piece.Settings!);
        });

    private static OperationRow Whole<T>(string word, string stage, string operation, Action<BuildSite, T> run) =>
        new(word, stage, operation, typeof(T), (site, pieces) => run(site, (T)pieces[0].Settings!));

    private static OperationRow Dressed<T>(string word, string stage, string operation, Action<DressingSite, PropCopies<T>> run) where T : PlacedProp =>
        new(word, stage, operation, typeof(T), (site, pieces) => run(site.Dressing, new PropCopies<T>((T)pieces[0].Settings!, pieces)));
}
