using PgmStudio.Build.Brushes;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>Settings that name the layer their piece stands on.</summary>
public interface IOnLayer
{
    /// <summary>The layer, or null for the ground.</summary>
    string? Layer { get; }
}

/// <summary>A number of courses in one column.</summary>
/// <param name="At">The column, in the piece's own frame.</param>
/// <param name="Course">The course, or how many.</param>
public readonly record struct ColumnCourse(Column At, int Course);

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
}

/// <summary>What the copy of a map at one of its stages is built from.</summary>
/// <param name="World">The map as it stood then.</param>
/// <param name="Number">The number of the copy in its row, counted from 1.</param>
/// <param name="Stage">The name of the stage.</param>
public sealed record StageCopySettings(VoxelWorld World, int Number, string Stage);
