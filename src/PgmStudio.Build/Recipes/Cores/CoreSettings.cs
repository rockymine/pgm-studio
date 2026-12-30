using PgmStudio.Build.Place;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Reading;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.Cores;

/// <summary>What a core states.</summary>
/// <param name="Parts">The parts of its recipe.</param>
/// <param name="Layer"><inheritdoc cref="IOnLayer.Layer" path="/summary"/></param>
public sealed record CoreSettings(IReadOnlyList<StatedPart> Parts, string? Layer = null) : IOnLayer;
