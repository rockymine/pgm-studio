using PgmStudio.Build.Painting;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Paint;

/// <summary>What a map is painted with.</summary>
/// <param name="Themes">Every theme a cell may take, by the name its paint is logged under.</param>
/// <param name="At">What paints a cell of a layer.</param>
public sealed record MapPaint(IReadOnlyList<(string Name, TerrainTheme Theme)> Themes, Func<string, int, int, CellPaint> At)
{
    /// <summary>The paint of a map that states none.</summary>
    public static readonly MapPaint Plain = new([(PieceDefaults.Theme, TerrainTheme.Default)], (_, _, _) => new CellPaint(TerrainTheme.Default));
}
