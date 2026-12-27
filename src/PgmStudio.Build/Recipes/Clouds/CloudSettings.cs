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

namespace PgmStudio.Build.Recipes.Clouds;

/// <summary>What a cloud is built from.</summary>
/// <param name="Form">How its lobes lie.</param>
/// <param name="Span">How far its main lobe reaches, in blocks.</param>
/// <param name="Seed">What its rim is drawn by.</param>
public sealed record CloudSettings(CloudForm Form, double Span, uint Seed);
