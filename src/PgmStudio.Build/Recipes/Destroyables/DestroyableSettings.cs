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

namespace PgmStudio.Build.Recipes.Destroyables;

/// <summary>What a monument states, in its own frame.</summary>
/// <param name="Size">Its extent.</param>
/// <param name="Core">The bedrock centre inside it, or null for a solid one.</param>
/// <param name="Over">Blocks over the ground, for the plate.</param>
/// <param name="Layer"><inheritdoc cref="IOnLayer.Layer" path="/summary"/></param>
public sealed record DestroyableSettings(BlockSize Size, BlockSize? Core = null, int? Over = null, string? Layer = null) : IOnLayer;
