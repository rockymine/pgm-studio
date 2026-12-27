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

namespace PgmStudio.Build.Recipes.IronCubes;

/// <summary>What an iron cube states.</summary>
/// <param name="Size">Its edge in blocks.</param>
/// <param name="Layer"><inheritdoc cref="IOnLayer.Layer" path="/summary"/></param>
public sealed record CubeSettings(int Size, string? Layer = null) : IOnLayer;
