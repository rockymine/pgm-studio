using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.Outlines;

/// <summary>The line round the build areas.</summary>
/// <param name="Columns">Its columns in its own frame.</param>
public sealed record OutlineSettings(Columns Columns);
