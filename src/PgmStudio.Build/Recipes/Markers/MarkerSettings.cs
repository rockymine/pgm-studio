using PgmStudio.Build.Lay;
using PgmStudio.Build.Recipes.Stated;
using PgmStudio.Build.Reading;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.World;

using PgmStudio.Build.Place;

namespace PgmStudio.Build.Recipes.Markers;

/// <summary>What a goal's sky marker states.</summary>
/// <param name="Color">The colour of its wool.</param>
/// <param name="Width">Its columns along x.</param>
/// <param name="Depth">Its columns along z.</param>
/// <param name="Stated">Whether its goal states where it hangs.</param>
/// <param name="Layer"><inheritdoc cref="IOnLayer.Layer" path="/summary"/></param>
/// <param name="Form">The recipe laid for the standard marker, or null.</param>
public sealed record MarkerSettings(string Color, int Width = MarkerSeat.Size, int Depth = MarkerSeat.Size, bool Stated = false, string? Layer = null, StatedForm? Form = null) : IOnLayer;
