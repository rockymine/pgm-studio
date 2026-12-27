using PgmStudio.Build.Place;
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

namespace PgmStudio.Build.Recipes.Walls;

/// <summary>An approach wall over the ground it crosses.</summary>
/// <param name="Columns">Its local columns, each with the course it starts at.</param>
/// <param name="Top">Its top course.</param>
public sealed record WallSettings(IReadOnlyList<ColumnCourse> Columns, int Top);
