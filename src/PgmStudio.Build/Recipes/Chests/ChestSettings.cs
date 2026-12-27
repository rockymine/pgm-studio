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

namespace PgmStudio.Build.Recipes.Chests;

/// <summary>What a chest states.</summary>
/// <param name="Items">What it holds.</param>
/// <param name="Layer"><inheritdoc cref="IOnLayer.Layer" path="/summary"/></param>
/// <param name="Lid">Whether the block over it is cleared.</param>
/// <param name="OnGround">Whether it stands on the ground, as a prop does.</param>
public sealed record ChestSettings(IReadOnlyList<ChestItem> Items, string? Layer = null, bool Lid = true, bool OnGround = false) : IOnLayer;
