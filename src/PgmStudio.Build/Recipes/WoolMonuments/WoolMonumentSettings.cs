using PgmStudio.Build.Lay;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.WoolMonuments;

/// <summary>What the monument of a wool states.</summary>
/// <param name="Color">The colour of the wool.</param>
public sealed record WoolMonumentSettings(string Color);
