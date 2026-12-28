using PgmStudio.Build.Place;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Reading;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using static PgmStudio.Build.Place.SiteReadings;

namespace PgmStudio.Build.Recipes.Chests;

/// <summary>Where a chest stands.</summary>
public static class ChestSite
{
    /// <summary>A chest: at the course a piece states or on the ground under it, and as read for every other.</summary>
    public static SiteReading Read(BuildSite site, Piece piece) => piece.Settings is not ChestPiece chest ? new(piece.Settings!)
        : new ChestSettings(chest.Items, Lid: false, OnGround: chest.Course is null) is var settings && chest.Course is { } stated ? At(piece, stated, settings)
        : OnFoot(site, piece, settings, ChestRecipe.Build(settings));
}
