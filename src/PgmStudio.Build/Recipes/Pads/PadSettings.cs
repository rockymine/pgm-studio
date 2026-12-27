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

namespace PgmStudio.Build.Recipes.Pads;

/// <summary>What a pad states.</summary>
/// <param name="Size">Its edge in blocks.</param>
/// <param name="Color">The colour of its wool, or null for a stated material.</param>
public sealed record PadSettings(int Size, string? Color = null);
