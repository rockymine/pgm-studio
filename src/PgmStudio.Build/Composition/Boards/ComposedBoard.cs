using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Composition;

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
    public required FoldMode Symmetry { get; init; }

    /// <summary>The surface height every rectangle stands at, in blocks.</summary>
    public required int Surface { get; init; }

    /// <summary>Players per team.</summary>
    public int MaxPlayers { get; init; } = 12;

    /// <summary>The board's name.</summary>
    public string Name { get; init; } = "";

    /// <summary>The unit's rectangles, and the buffers that state its enclosed void.</summary>
    public List<BoardRect> Rects { get; init; } = [];

    /// <summary>The build zones over the void: the mid band.</summary>
    public List<BoardZone> Zones { get; init; } = [];

    /// <summary>The unit's spawns.</summary>
    public List<SpawnMarker> Spawns { get; init; } = [];

    /// <summary>The unit's wools.</summary>
    public List<WoolMarker> Wools { get; init; } = [];

    /// <summary>The defence walls, each over the seam of two pieces.</summary>
    public List<BoardWall> Walls { get; init; } = [];

    /// <summary>A copy holding <paramref name="buffers"/> beside its own rectangles, with every marker named
    /// <c>{kind}-{n}</c> in list order.</summary>
    internal ComposedBoard WithBuffers(IEnumerable<BoardRect> buffers)
    {
        var next = 1;
        return new ComposedBoard
        {
            Cell = Cell, Symmetry = Symmetry, Surface = Surface, MaxPlayers = MaxPlayers, Name = Name,
            Rects = [.. Rects, .. buffers],
            Zones = [.. Zones],
            Spawns = [.. Spawns.Select((spawn, i) => spawn with { Id = $"spawn-{i + 1}" })],
            Wools = [.. Wools.Select(wool => wool with { Id = $"wool-{next++}" })],
            Walls = [.. Walls],
        };
    }
}

/// <summary>One rectangle of the unit: its id, its role and where it lies.</summary>
public sealed record BoardRect(string Id, string Role, ColumnRect Rect);

/// <summary>A build zone over the void, in cells.</summary>
public sealed record BoardZone(string Id, ColumnRect Rect);

/// <summary>A spawn on its piece: <c>At</c> in blocks from the piece's minimum corner, and the facing word.</summary>
public sealed record SpawnMarker(string RectId, double[] At, string Facing, string Id = "");

/// <summary>A wool on its piece: <c>At</c> in blocks from the piece's minimum corner.</summary>
public sealed record WoolMarker(string RectId, double[] At, string Id = "");

/// <summary>A defence wall over the seam of pieces <c>A</c> and <c>B</c>.</summary>
public sealed record BoardWall(string A, string B);

/// <summary>Where a marker stands, read off its piece.</summary>
public static class BoardMarkers
{
    /// <summary>The marker's block, from its piece's block rect.</summary>
    public static (double X, double Z) Block(ColumnRect piece, double[] at) =>
        (piece.MinX + at[0], piece.MinZ + at[1]);

    /// <summary>The marker's cell, from its piece's cell rect.</summary>
    public static (double X, double Z) Cell(ColumnRect rect, double[] at, int cell) =>
        (rect.MinX + at[0] / (double)cell, rect.MinZ + at[1] / (double)cell);
}
