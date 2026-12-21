using System.Text.Json;
using PgmStudio.Contracts;
using PgmStudio.Data.Map;
using PgmStudio.Domain;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Services;

/// <summary>
/// What refuses a map's places document: one that does not bind, a place with no id, two places stating one id,
/// a shape that is not one or that carries the wrong number of points, a height on the wrong shape or on some of a
/// line's points and not the rest, a kind that is not one or not one the shape takes, and a place holding a play
/// piece the map has none of. A name may be empty and a place may hold nothing; the document stores what an author
/// is still drawing.
/// </summary>
public static class PlacesCheck
{
    /// <summary>The document read out of <paramref name="json"/>, or the findings that refuse it, checked against
    /// the play pieces of <paramref name="intent"/>.</summary>
    public static (PlacesDocument? Places, Findings Refused) Check(string json, MapIntent intent)
    {
        if (DocumentBinding.Unbindable("places", json, text => JsonSerializer.Deserialize<PlacesDocument>(text, MapArtifactStore.Json))
            is { } unbound) return (null, Findings.Of(unbound));
        var document = JsonSerializer.Deserialize<PlacesDocument>(json, MapArtifactStore.Json) ?? new PlacesDocument();

        var refused = new List<Finding>();
        var pieces = new HashSet<string>(PlayPieces.Of(intent).Select(piece => piece.Id), StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var places = document.Places ?? [];
        for (var at = 0; at < places.Count; at++)
        {
            var place = places[at];
            var field = $"places[{at}]";
            if (string.IsNullOrEmpty(place.Id))
                refused.Add(new Finding(RequestRules.Unreadable, $"the place at {field} has no `id`", Field: $"{field}.id"));
            else if (!seen.Add(place.Id))
                refused.Add(new Finding(RequestRules.Taken, $"the id '{place.Id}' at {field} is already a place's",
                    Field: $"{field}.id", Subjects: [place.Id]));

            var count = place.Points?.Length ?? 0;
            if (PlaceShapes.Points(place.Shape) is not var (least, most))
                refused.Add(new Finding(RequestRules.Unreadable,
                    $"the `shape` of {field} is '{place.Shape}', not one of {string.Join(", ", PlaceShapes.All)}",
                    Field: $"{field}.shape"));
            else if (count < least || count > most)
                refused.Add(new Finding(RequestRules.Unreadable,
                    $"the {place.Shape} at {field} has {count} points, and a {place.Shape} takes "
                    + (least == most ? $"{least}" : $"{least} or more"), Field: $"{field}.points"));
            var raised = place.Points?.Count(point => point is { Length: 3 }) ?? 0;
            if (place.Points?.Any(point => point is not { Length: 2 or 3 } || !point.All(double.IsFinite)) is true)
                refused.Add(new Finding(RequestRules.Unreadable, $"a point of {field} is not [x, z] or [x, z, y]",
                    Field: $"{field}.points"));
            else if (raised > 0 && place.Shape is PlaceShapes.Rectangle or PlaceShapes.Polygon)
                refused.Add(new Finding(RequestRules.Unreadable,
                    $"the {place.Shape} at {field} gives its points a height, and a {place.Shape} states its `floor`",
                    Field: $"{field}.points"));
            else if (raised > 0 && raised < count)
                refused.Add(new Finding(RequestRules.Unreadable,
                    $"the {place.Shape} at {field} gives {raised} of its {count} points a height, and a {place.Shape} "
                    + "gives every point one or none", Field: $"{field}.points"));

            if (place.Floor is { } floor && !double.IsFinite(floor))
                refused.Add(new Finding(RequestRules.Unreadable, $"the `floor` of {field} is not a finite number",
                    Field: $"{field}.floor"));
            else if (place.Floor is not null && place.Shape is PlaceShapes.Point or PlaceShapes.Polyline)
                refused.Add(new Finding(RequestRules.Unreadable,
                    $"the {place.Shape} at {field} states a `floor`, and a {place.Shape} carries its height on its points",
                    Field: $"{field}.floor"));

            if (place.Kind is { } kind && !PlaceKinds.All.Contains(kind))
                refused.Add(new Finding(RequestRules.Unreadable,
                    $"the `kind` of {field} is '{kind}', not one of {string.Join(", ", PlaceKinds.All)}",
                    Field: $"{field}.kind"));
            else if (place.Kind is { } placed && PlaceShapes.All.Contains(place.Shape)
                     && !PlaceKinds.Shapes(placed).Contains(place.Shape))
                refused.Add(new Finding(RequestRules.Unreadable,
                    $"the {placed} at {field} is a {place.Shape}, and a {placed} is a "
                    + string.Join(" or ", PlaceKinds.Shapes(placed)), Field: $"{field}.kind"));

            if (place.Holds is { Length: > 0 } held && !pieces.Contains(held))
                refused.Add(new Finding(RequestRules.NoSuchSubject,
                    $"the place at {field} holds '{held}', and the map has no play piece with that id",
                    Field: $"{field}.holds", Subjects: [held]));
        }
        if (document.Verdict is { } verdict && !PlaceVerdicts.All.Contains(verdict))
            refused.Add(new Finding(RequestRules.Unreadable,
                $"the `verdict` is '{verdict}', not one of {string.Join(", ", PlaceVerdicts.All)}", Field: "verdict"));
        if (document.Area is { } area && (area.Length != 4 || area[2] <= area[0] || area[3] <= area[1]))
            refused.Add(new Finding(RequestRules.Unreadable,
                "the `area` is not [minX, minZ, maxX, maxZ] with each max past its min", Field: "area"));
        return refused.Count > 0 ? (null, Findings.Of([.. refused])) : (document, Findings.None);
    }
}
