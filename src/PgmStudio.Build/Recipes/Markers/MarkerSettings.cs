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

namespace PgmStudio.Build.Recipes.Markers;

/// <summary>What a goal's sky marker states.</summary>
/// <param name="Color">The colour of its wool.</param>
/// <param name="Width">Its columns along x.</param>
/// <param name="Depth">Its columns along z.</param>
public sealed record MarkerSettings(string Color, int Width = MarkerSeat.Size, int Depth = MarkerSeat.Size);
