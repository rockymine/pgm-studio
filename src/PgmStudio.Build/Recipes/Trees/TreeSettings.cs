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

namespace PgmStudio.Build.Recipes.Trees;

/// <summary>What a tree is built from.</summary>
/// <param name="Style">Its species and size, or its copied blocks.</param>
/// <param name="Seed">What its crown is drawn by.</param>
public sealed record TreeSettings(TreeStyle Style, uint Seed);
