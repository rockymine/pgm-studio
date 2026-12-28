using PgmStudio.Build.Lay;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.Fluids;

/// <summary>One column a fluid takes.</summary>
/// <param name="At">The column, in the piece's own frame.</param>
/// <param name="Ground">The top course of its ground.</param>
/// <param name="Line">The top course of the fluid.</param>
/// <param name="Bed">The course of its bed, or null where its ground stays.</param>
public readonly record struct FluidColumn(Column At, int Ground, int Line, int? Bed)
{
    /// <summary>The lowest course of the fluid.</summary>
    public int Floor => Math.Min(Bed ?? Ground, Ground) + 1;
}

/// <summary>What a fluid builds from, in its own frame.</summary>
/// <param name="Columns">The columns it fills.</param>
/// <param name="Fluid">The block it is filled with.</param>
/// <param name="Falls">Where its water falls past the edge of the ground.</param>
/// <param name="Dry">The map columns of its bed that kept clear ground leaves dry.</param>
public sealed record FluidSettings(IReadOnlyList<FluidColumn> Columns, BlockState Fluid, IReadOnlyList<BlockPlace> Falls, IReadOnlyList<(Column Cell, string Line)> Dry)
{
    /// <summary>The blocks under the fluid that lose their grass.</summary>
    public IReadOnlyList<LaidBlock> Bared { get; init; } = [];

    /// <summary>The map columns of its bed that it fills where a line that only complains does not hold.</summary>
    public IReadOnlyList<(Column Cell, string Line)> Warned { get; init; } = [];
}
