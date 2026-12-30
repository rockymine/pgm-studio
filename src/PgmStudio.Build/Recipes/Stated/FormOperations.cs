using PgmStudio.Build.Place;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Recipes.Markers;
using PgmStudio.Build.Recipes.Observers;
using PgmStudio.Build.Recipes.Pads;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.Stated;

/// <summary>Paints the standard pieces a map's own recipe replaced.</summary>
public static class FormOperations
{
    private static readonly string[] ObserverFloor = [StampParts.Floor, StampParts.Body];

    /// <summary>Lays the paint of each copy's recipe, where it has one.</summary>
    public static void Noted(BuildSite site, IReadOnlyList<Piece> copies, IReadOnlyList<ReadyPiece> ready)
    {
        foreach (var built in ready)
        {
            var (form, parts) = built.Settings switch
            {
                MarkerSettings marker => (marker.Form, null),
                PadSettings pad => (pad.Form, null),
                ObserverSettings stand => (stand.Form, ObserverFloor),
                _ => (null, (string[]?)null),
            };
            if (form is { Paint.Count: > 0 }) PiecePaint.LayForm(site.World, site.Log, site.Around, built.Piece, form, parts);
        }
    }
}
