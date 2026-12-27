using PgmStudio.Build.Place;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.IronCubes;

/// <summary>What an iron cube states.</summary>
/// <param name="Size">Its edge in blocks.</param>
/// <param name="Layer"><inheritdoc cref="IOnLayer.Layer" path="/summary"/></param>
public sealed record CubeSettings(int Size, string? Layer = null) : IOnLayer;
