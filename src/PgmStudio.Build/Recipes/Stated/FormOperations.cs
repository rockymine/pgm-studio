using PgmStudio.Build.Place;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Recipes.Markers;
using PgmStudio.Build.Recipes.Pads;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.Stated;

/// <summary>Paints the standard pieces a map's own recipe replaced.</summary>
public static class FormOperations
{
    /// <summary>Lays the paint of each copy's recipe, where it has one.</summary>
    public static void Noted(BuildSite site, IReadOnlyList<Piece> copies, IReadOnlyList<ReadyPiece> ready)
    {
        foreach (var built in ready)
            if (built.Settings switch { MarkerSettings marker => marker.Form, PadSettings pad => pad.Form, _ => null } is { Paint.Count: > 0 } form)
                PiecePaint.LayForm(site.World, site.Log, site.Around, built.Piece, form);
    }
}
