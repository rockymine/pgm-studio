using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Paint;

/// <summary>What a map is painted with.</summary>
/// <param name="Themes">Every theme a cell may take, by its name in the log.</param>
/// <param name="Images">Where each image of a theme's piece stands, the drawn one first.</param>
/// <param name="At">What paints a cell of a layer.</param>
public sealed record MapPaint(IReadOnlyList<(string Name, TerrainTheme Theme)> Themes, IReadOnlyList<Frame> Images, Func<string, int, int, CellPaint> At)
{
    /// <summary>The rules held to a fluid, filled at paint time.</summary>
    public IReadOnlyList<WetCells> Waters { get; init; } = [];

    /// <summary>What paints a cell of a layer, or of the ground where none is named.</summary>
    public CellPaint Over(string? layer, int x, int z) => At(layer is { Length: > 0 } ? layer : LayoutText.GroundId, x, z);

    /// <summary>The paint of a map that states none.</summary>
    public static readonly MapPaint Plain = new([(PieceDefaults.Theme, TerrainTheme.Default)], [default], (_, _, _) => new CellPaint(TerrainTheme.Default));
}

/// <summary>The columns a paint rule holds to a fluid.</summary>
/// <param name="Fluid">The fluid prop's id.</param>
/// <param name="Width">The blocks reached past a wet column.</param>
/// <param name="Cells">The columns, empty until the map is painted.</param>
public sealed record WetCells(string Fluid, double Width, HashSet<Column> Cells);
