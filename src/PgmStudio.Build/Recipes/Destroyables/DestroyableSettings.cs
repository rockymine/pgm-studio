using PgmStudio.Build.Reading;
using PgmStudio.Build.Place;
using PgmStudio.Build.Lay;
using PgmStudio.Intent;

namespace PgmStudio.Build.Recipes.Destroyables;

/// <summary>What a monument states, in its own frame.</summary>
/// <param name="Parts">The parts of its recipe, its column at 0, 0.</param>
/// <param name="Over">Blocks over the ground, for the plate.</param>
/// <param name="Layer"><inheritdoc cref="IOnLayer.Layer" path="/summary"/></param>
public sealed record DestroyableSettings(IReadOnlyList<StatedPart> Parts, int? Over = null, string? Layer = null) : IOnLayer;
