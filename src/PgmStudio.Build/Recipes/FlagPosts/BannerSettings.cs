using PgmStudio.Build.Place;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Reading;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.FlagPosts;

/// <summary>What a flag's banner states.</summary>
/// <param name="Color">Its colour.</param>
/// <param name="Yaw">The way it faces, or null for south.</param>
/// <param name="Layer"><inheritdoc cref="IOnLayer.Layer" path="/summary"/></param>
/// <param name="Patterns">The patterns over the dye, as the authored side states them.</param>
/// <param name="Mirrored">Whether its side is a mirror image of the authored one.</param>
public sealed record BannerSettings(string Color, double? Yaw = null, string? Layer = null,
    IReadOnlyList<BannerPattern>? Patterns = null, bool Mirrored = false) : IOnLayer;
