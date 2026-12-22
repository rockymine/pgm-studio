using PgmStudio.Geom;

namespace PgmStudio.Render.Debug;

/// <summary>How a <see cref="DebugBoard"/> is framed: the blocks to show and the pixels a block takes.</summary>
/// <param name="Crop">The blocks drawn, or null for the whole board.</param>
/// <param name="CellPixels">Pixels a block takes; zero picks one from the crop's width.</param>
/// <param name="Numbers">Print each block's height.</param>
/// <param name="Legend">Draw the legend under the picture.</param>
/// <param name="Labels">Print the labels of regions and marks.</param>
/// <param name="Grid">Draw the block grid; off unless asked for.</param>
/// <param name="Rulers">Draw the coordinate rulers.</param>
public readonly record struct DebugView(ColumnRect? Crop = null, int CellPixels = 0, bool Numbers = true,
    bool Legend = true, bool Labels = true, bool Grid = false, bool Rulers = true)
{
    /// <summary>The whole board with everything drawn, which a default view is not.</summary>
    public static DebugView Full => new(null, 0);

    /// <summary>The ground alone, with nothing drawn round it.</summary>
    public static DebugView Bare(int cellPixels) => new(null, cellPixels, Numbers: false, Legend: false, Labels: false, Grid: false, Rulers: false);
}
