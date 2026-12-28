using PgmStudio.Build.Place;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Reading;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using static PgmStudio.Build.Place.SiteReadings;

namespace PgmStudio.Build.Recipes.Stated;

/// <summary>Where a stated recipe stands.</summary>
public static class StatedSite
{
    /// <summary>A stated recipe at its course, or its height over the lowest ground or bed under its foot.</summary>
    public static SiteReading Read(BuildSite site, Piece piece)
    {
        var stated = (RecipedPiece)piece.Settings!;
        var built = StatedRecipe.Build(stated.Blocks!);
        return stated.Course is { } course ? At(piece, course, stated.Blocks!) with { Built = built }
            : OnFoot(site, piece, stated.Blocks!, built, (stated.Height as Height.Area)?.Difference ?? 0);
    }
}
