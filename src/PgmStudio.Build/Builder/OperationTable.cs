using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Builder;

/// <summary>When and how one kind of piece is built.</summary>
/// <param name="Word">The kind, a <see cref="PieceKinds"/> word.</param>
/// <param name="Stage">The stage it is built in, a <see cref="BuildStages"/> word.</param>
/// <param name="Operation">What building it does, a <see cref="BuildOperations"/> word.</param>
/// <param name="Run">Builds one piece on the site.</param>
public sealed record OperationRow(string Word, string Stage, string Operation, Action<BuildSite, Piece> Run);

/// <summary>Which operation builds which piece, one row a piece word.</summary>
public static class OperationTable
{
    /// <summary>The rows of every word the piece list holds.</summary>
    public static readonly IReadOnlyList<OperationRow> Rows =
    [
        Placed<Intent.WoolIntent>(PieceKinds.WoolRoom, BuildStages.GamePieces, RoomOperations.WoolRoom),
        Placed<Intent.WoolIntent>(PieceKinds.WoolSpawn, BuildStages.GamePieces, RoomOperations.WoolSpawn),
        Placed<Intent.SpawnIntent>(PieceKinds.Spawn, BuildStages.GamePieces, RoomOperations.Spawn),
        Placed<Intent.SpawnIntent>(PieceKinds.SpawnPoint, BuildStages.GamePieces, RoomOperations.SpawnPoint),
        Placed<Intent.WallStructure>(PieceKinds.Wall, BuildStages.GamePieces, StructureOperations.Wall),
        Placed<CubeSettings>(PieceKinds.IronCube, BuildStages.GamePieces, StructureOperations.IronCube),
        Placed<ChestSettings>(PieceKinds.Chest, BuildStages.GamePieces, StructureOperations.Chest),
        Placed<Intent.RedstoneLine>(PieceKinds.RedstoneLine, BuildStages.GamePieces, StructureOperations.RedstoneLine),
        Placed<Intent.BuildIntent>(PieceKinds.Outline, BuildStages.GamePieces, StructureOperations.Outline),
        Placed<Intent.DestroyableIntent>(PieceKinds.Destroyable, BuildStages.GamePieces, GoalOperations.Destroyable),
        Placed<Intent.CoreIntent>(PieceKinds.Core, BuildStages.GamePieces, GoalOperations.Core),
        Placed<Intent.ControlPointIntent>(PieceKinds.ControlPoint, BuildStages.GamePieces, GoalOperations.ControlPoint),
        Placed<BannerSettings>(PieceKinds.FlagPost, BuildStages.GamePieces, StructureOperations.Banner),
        Placed<MarkerSettings>(PieceKinds.Marker, BuildStages.GamePieces, GoalOperations.Marker),
        Placed<Intent.SpawnerIntent>(PieceKinds.Spawner, BuildStages.Populate, StructureOperations.SpawnerPad),
        Placed<Intent.ScoreBoxIntent>(PieceKinds.ScoreBox, BuildStages.GamePieces, StructureOperations.ScoreBox),
        Placed<Intent.ObserverIntent>(PieceKinds.Observer, BuildStages.Populate, StructureOperations.Observer),
    ];

    private static readonly IReadOnlyDictionary<string, OperationRow> ByWord = Rows.ToDictionary(row => row.Word, StringComparer.Ordinal);

    /// <summary>The row of a piece word; a word without one throws.</summary>
    public static OperationRow Of(string word) => ByWord.TryGetValue(word, out var row)
        ? row : throw new ArgumentException($"no operation builds a '{word}'", nameof(word));

    private static OperationRow Placed<T>(string word, string stage, Action<BuildSite, Piece, T> run) =>
        new(word, stage, BuildOperations.Place, (site, piece) => run(site, piece, (T)piece.Settings!));
}
