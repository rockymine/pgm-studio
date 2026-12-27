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

namespace PgmStudio.Build.Recipes.RedstoneLines;

/// <summary>What an entrance line states.</summary>
/// <param name="From">One end, in its own frame.</param>
/// <param name="To">The other end.</param>
/// <param name="Layer">The layer it lies on, or null for the ground.</param>
public sealed record LineSettings(Column From, Column To, string? Layer = null) : IOnLayer;
