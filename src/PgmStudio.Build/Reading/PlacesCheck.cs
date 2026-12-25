using System.Text.Json;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>What refuses a map's places document: its outlines (<see cref="PlaceFields"/>), ids, heights, kinds and what each place holds.</summary>
public static class PlacesCheck
{
    /// <summary>The findings that refuse a places document, none where it can be stored.</summary>
    /// <param name="json">The document as posted.</param>
    /// <param name="pieces">The id of every play piece a place may hold.</param>
    public static Findings Check(string json, IReadOnlySet<string> pieces)
    {
        if (DocumentBinding.Unbindable("places", json, text => JsonSerializer.Deserialize<PlacesDocument>(text, JsonSerializerOptions.Web))
            is { } unbound) return Findings.Of(unbound);
        var document = JsonSerializer.Deserialize<PlacesDocument>(json, JsonSerializerOptions.Web) ?? new PlacesDocument();

        var refused = FieldCheck.Of(PlaceFields.Rows, document).ToList();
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

            if (place.Outline is not { } outline)
            {
                refused.Add(new Finding(RequestRules.Unreadable, $"the place at {field} has no `outline`", Field: $"{field}.outline"));
                continue;
            }
            var word = outline.Type;
            var count = outline.Vertices?.Length ?? 0;
            var raised = outline.Vertices?.Count(point => point is { Length: 3 }) ?? 0;
            if (Endless(outline) is { } endless)
                refused.Add(new Finding(RequestRules.Unreadable, $"the `{endless}` of {field} is not a finite number",
                    Field: $"{field}.outline.{endless}"));
            if (outline.Vertices?.Any(point => point is { Length: > 3 }) is true)
                refused.Add(new Finding(RequestRules.Unreadable, $"a point of {field} is not [x, z] or [x, z, y]",
                    Field: $"{field}.outline.vertices"));
            else if (raised > 0 && word is not (OutlineKinds.Point or OutlineKinds.Polyline))
                refused.Add(new Finding(RequestRules.Unreadable,
                    $"the {word} at {field} gives its points a height, and a {word} states its `floor`",
                    Field: $"{field}.outline.vertices"));
            else if (raised > 0 && raised < count)
                refused.Add(new Finding(RequestRules.Unreadable,
                    $"the {word} at {field} gives {raised} of its {count} points a height, and a {word} "
                    + "gives every point one or none", Field: $"{field}.outline.vertices"));

            if (place.Floor is { } floor && !double.IsFinite(floor))
                refused.Add(new Finding(RequestRules.Unreadable, $"the `floor` of {field} is not a finite number",
                    Field: $"{field}.floor"));
            else if (place.Floor is not null && word is OutlineKinds.Point or OutlineKinds.Polyline)
                refused.Add(new Finding(RequestRules.Unreadable,
                    $"the {word} at {field} states a `floor`, and a {word} carries its height on its points",
                    Field: $"{field}.floor"));

            if (place.Reach is not null && word != OutlineKinds.Point)
                refused.Add(new Finding(RequestRules.Unreadable,
                    $"the {word} at {field} states a `reach`, which only a {OutlineKinds.Point} takes", Field: $"{field}.reach"));

            if (place.Kind is { } kind && !PlaceKinds.All.Contains(kind))
                refused.Add(new Finding(RequestRules.Unreadable,
                    $"the `kind` of {field} is '{kind}', not one of {string.Join(", ", PlaceKinds.All)}",
                    Field: $"{field}.kind"));
            else if (place.Kind is { } placed && OutlineKinds.All.Contains(word)
                     && !PlaceKinds.Outlines(placed).Contains(word))
                refused.Add(new Finding(RequestRules.Unreadable,
                    $"the {placed} at {field} is a {word}, and a {placed} is a "
                    + string.Join(" or ", PlaceKinds.Outlines(placed)), Field: $"{field}.kind"));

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
        return refused;
    }

    private static string? Endless(StatedOutline outline) => new (string Field, IEnumerable<double?> Numbers)[]
    {
        ("min_x", [outline.MinX]), ("min_z", [outline.MinZ]), ("max_x", [outline.MaxX]), ("max_z", [outline.MaxZ]),
        ("center_x", [outline.CenterX]), ("center_z", [outline.CenterZ]), ("radius", [outline.Radius]), ("radius_z", [outline.RadiusZ]), ("turn", [outline.Turn]),
        ("vertices", outline.Vertices?.SelectMany(point => point ?? []).Cast<double?>() ?? []),
        ("controls", outline.Controls?.Values.SelectMany(at => new[] { at?.In, at?.Out }).SelectMany(handle => handle ?? []).Cast<double?>() ?? []),
    }.FirstOrDefault(stated => stated.Numbers.Any(number => number is { } value && !double.IsFinite(value))).Field;
}
