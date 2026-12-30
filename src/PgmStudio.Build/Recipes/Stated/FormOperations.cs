using PgmStudio.Build.Place;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Recipes.Markers;
using PgmStudio.Build.Recipes.Observers;
using PgmStudio.Build.Recipes.Pads;
using PgmStudio.Build.Recipes.WoolSpawns;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.Stated;

/// <summary>Paints the standard pieces a map's own recipe replaced.</summary>
public static class FormOperations
{
    private static readonly string[] ObserverFloor = [StampParts.Floor, StampParts.Body];
    private static readonly string[] PadParts = [StampParts.Pad, StampParts.Body];

    private static Finding? LostToHolders(ReadyPiece built)
    {
        var parts = built.Stamp.Parts.OfType<StampPart>().ToList();
        var holders = parts.Where(part => part.Name is StampParts.Holders or StampParts.Signs or StampParts.Skull)
            .SelectMany(part => part.Blocks).Select(block => (block.X, block.Y, block.Z)).ToHashSet();
        var lost = parts.Where(part => part.Name == StampParts.Body).SelectMany(part => part.Blocks)
            .Where(block => holders.Contains((block.X, block.Y, block.Z))).Select(block => built.Piece.Placement.Frame.ToMap(new Column(block.X, block.Z))).ToList();
        return lost.Count == 0 ? null
            : new(DressingRules.UnderSign, $"observer recipe loses {Wording.Count(lost.Count, "block", "blocks")} to the sign holders, "
                + $"first at ({lost[0].X}, {lost[0].Z})", Severity.Complaint, Subjects: [PieceKinds.Observer]) { Name = "observer block under a sign" };
    }

    /// <summary>Lays the paint of each copy's recipe, where it has one.</summary>
    public static void Noted(BuildSite site, IReadOnlyList<Piece> copies, IReadOnlyList<ReadyPiece> ready)
    {
        foreach (var built in ready)
        {
            var (form, parts) = built.Settings switch
            {
                MarkerSettings marker => (marker.Form, null),
                PadSettings pad => (pad.Form, null),
                WoolSpawnSettings wool => (wool.Pad.Form, PadParts),
                ObserverSettings stand => (stand.Form, ObserverFloor),
                _ => (null, (string[]?)null),
            };
            if (form is { Paint.Count: > 0 }) PiecePaint.LayForm(site.World, site.Log, site.Around, built.Piece, form, parts);
            if (built.Settings is ObserverSettings { Form: not null } && LostToHolders(built) is { } lost) site.Placed.Answers.Add(lost);
        }
    }
}
