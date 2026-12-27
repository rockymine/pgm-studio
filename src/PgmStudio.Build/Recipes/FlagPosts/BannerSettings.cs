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
public sealed record BannerSettings(string Color, double? Yaw = null, string? Layer = null) : IOnLayer;
