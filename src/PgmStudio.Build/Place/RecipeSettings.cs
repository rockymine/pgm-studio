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
