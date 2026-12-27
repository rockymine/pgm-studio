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

namespace PgmStudio.Build.Recipes.Cores;

/// <summary>What a core states.</summary>
/// <param name="Size">The edge of its casing.</param>
/// <param name="Height">Its height.</param>
/// <param name="Shell">How thick the casing is.</param>
/// <param name="OpenTop">Whether its lava is open to the sky.</param>
/// <param name="Layer"><inheritdoc cref="IOnLayer.Layer" path="/summary"/></param>
public sealed record CoreSettings(int Size, int Height, int Shell, bool OpenTop = false, string? Layer = null) : IOnLayer;
