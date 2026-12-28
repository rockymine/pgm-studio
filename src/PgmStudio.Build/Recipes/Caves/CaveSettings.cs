using PgmStudio.Build.Brushes;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.Caves;

/// <summary>What a carve builds from, in its own frame.</summary>
/// <param name="Carve">The carve as stated.</param>
/// <param name="Areas">The outlines it is cut along.</param>
/// <param name="Ground">The ground it is cut out of.</param>
public sealed record CarveSettings(CarveSpec Carve, IReadOnlyList<MaskArea> Areas, CarveGround Ground);
