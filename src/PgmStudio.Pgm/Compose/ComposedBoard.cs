using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Compose;

/// <summary>
/// The composer's own working board, in cells: one team unit's pieces, the mid band, the spawn, the wools and
/// the walls, authored once and fanned by <see cref="Symmetry"/>. It is held in memory only and compiles one way
/// into the sketch layout and intent a composed board is handed over as (<see cref="ComposedSketch"/>). Piece
/// rects are signed cells about the symmetry centre; a marker's <c>At</c> is blocks from its piece's minimum
/// corner.
/// </summary>
public sealed class ComposedBoard
{
    /// <summary>Blocks per cell.</summary>
    public required int Cell { get; init; }

    /// <summary>The symmetry the unit is fanned by.</summary>
    public required string Symmetry { get; init; }

    /// <summary>The base surface height a piece stating none stands at, in blocks.</summary>
    public required int Surface { get; init; }

    /// <summary>Players per team.</summary>
    public int MaxPlayers { get; init; } = 12;

    /// <summary>The board's name.</summary>
    public string Name { get; init; } = "";

    /// <summary>The unit's rectangles, and the buffers that state its enclosed void.</summary>
    public List<BoardPiece> Pieces { get; init; } = [];

    /// <summary>The build zones over the void: the mid band.</summary>
    public List<BoardZone> Zones { get; init; } = [];

    /// <summary>The unit's spawns.</summary>
    public List<SpawnMarker> Spawns { get; init; } = [];

    /// <summary>The unit's wools.</summary>
    public List<WoolMarker> Wools { get; init; } = [];

    /// <summary>The defence walls, each over the seam of two pieces.</summary>
    public List<BoardWall> Walls { get; init; } = [];

    /// <summary>A copy holding <paramref name="extra"/> pieces beside its own, with every marker named
    /// <c>{kind}-{n}</c> in list order.</summary>
    internal ComposedBoard WithPieces(IEnumerable<BoardPiece> extra)
    {
        var next = 1;
        return new ComposedBoard
        {
            Cell = Cell, Symmetry = Symmetry, Surface = Surface, MaxPlayers = MaxPlayers, Name = Name,
            Pieces = [.. Pieces, .. extra],
            Zones = [.. Zones],
            Spawns = [.. Spawns.Select((spawn, i) => spawn with { Id = $"spawn-{i + 1}" })],
            Wools = [.. Wools.Select(wool => wool with { Id = $"wool-{next++}" })],
            Walls = [.. Walls],
        };
    }
}

/// <summary>One rectangle of the unit: its id, its role, its cell rect and the surface it stands at where that
/// is not the board's.</summary>
public sealed record BoardPiece(string Id, string Role, CellRect Rect, int? Surface = null);

/// <summary>A build zone over the void, in cells.</summary>
public sealed record BoardZone(string Id, CellRect Rect);

/// <summary>A spawn on its piece: <c>At</c> in blocks from the piece's minimum corner, and the facing word.</summary>
public sealed record SpawnMarker(string Piece, double[] At, string Facing, string Id = "");

/// <summary>A wool on its piece: <c>At</c> in blocks from the piece's minimum corner.</summary>
public sealed record WoolMarker(string Piece, double[] At, string Id = "");

/// <summary>A defence wall over the seam of pieces <c>A</c> and <c>B</c>.</summary>
public sealed record BoardWall(string A, string B);

/// <summary>Where a marker stands, read off its piece.</summary>
public static class BoardMarkers
{
    /// <summary>The marker's block, from its piece's block rect.</summary>
    public static (double X, double Z) Block(ColumnRect piece, double[] at) =>
        (piece.MinX + at[0], piece.MinZ + at[1]);

    /// <summary>The marker's cell, from its piece's cell rect.</summary>
    public static (double X, double Z) Cell(CellRect rect, double[] at, int cell) =>
        (rect.X + at[0] / (double)cell, rect.Z + at[1] / (double)cell);
}
