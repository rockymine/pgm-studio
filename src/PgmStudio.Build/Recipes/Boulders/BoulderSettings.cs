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

namespace PgmStudio.Build.Recipes.Boulders;

/// <summary>What a boulder is built from.</summary>
/// <param name="Style">Its form, size and rock.</param>
/// <param name="Seed">What its lumps are drawn by.</param>
/// <param name="Rise">How far its ground rises a block along x and z.</param>
public sealed record BoulderSettings(BoulderStyle Style, uint Seed, (double X, double Z) Rise = default);
