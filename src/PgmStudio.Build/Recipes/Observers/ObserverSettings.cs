using PgmStudio.Build.Lay;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Recipes.Stated;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.Observers;

/// <summary>Where a sign holder of the observer stand stands.</summary>
/// <param name="At">Its frame, in the frame of the pad.</param>
/// <param name="Course">Its course over the pad's.</param>
public readonly record struct HolderPlace(Frame At, int Course);

/// <summary>What an observer stand is built of and says.</summary>
/// <param name="Holders">Its sign holders.</param>
/// <param name="Platform">The columns of its stone, or null where the map builds it.</param>
/// <param name="MapName">What its signs call the map.</param>
/// <param name="Authors">Who made the map; none leaves the signs of the authors off.</param>
/// <param name="Gamemodes">What the map is played as; none leaves that line off.</param>
/// <param name="Form">The recipe laid for the pad, or null.</param>
/// <param name="Head">The head over each authors' block, or null.</param>
public sealed record ObserverSettings(IReadOnlyList<HolderPlace> Holders, ColumnRect? Platform, string MapName, IReadOnlyList<string> Authors, IReadOnlyList<string> Gamemodes, StatedForm? Form = null, string? Head = null);
