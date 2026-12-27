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

/// <summary>What the copy of a map at one of its stages is built from.</summary>
/// <param name="World">The map as it stood then.</param>
/// <param name="Number">The number of the copy in its row, counted from 1.</param>
/// <param name="Stage">The name of the stage.</param>
public sealed record StageCopySettings(VoxelWorld World, int Number, string Stage);
