using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>The checked fields of the places' outlines.</summary>
public static class PlaceFields
{
    private static readonly OutlineUse Drawn =
        new("places", "places[].outline", OutlineKinds.Drawn, RequestRules.Unreadable, RequestRules.Unreadable, Severity.Refusal);

    /// <summary>Every checked field.</summary>
    public static IReadOnlyList<FieldRow<PlacesDocument>> Rows { get; } =
    [
        .. OutlineFields.Rows<PlacesDocument>(Drawn, Outlines),
        new FieldRow<PlacesDocument, double?>("places", "places[].reach", "reach", RequestRules.Unreadable, Severity.Refusal,
            new NumberIn("blocks", Least: 0, Above: true),
            document => Stated(document).Select(place => new FieldPlace<double?>($"{place.Where}.reach", place.Place.Reach, place.Named, place.Subjects))),
    ];

    private static IEnumerable<OutlineAt> Outlines(PlacesDocument document) =>
        Stated(document).Where(place => place.Place.Outline is not null)
            .Select(place => new OutlineAt(place.Place.Outline, $"{place.Where}.outline", place.Named, place.Subjects));

    private static IEnumerable<(Vocabulary.Place Place, string Where, string Named, IReadOnlyList<string>? Subjects)> Stated(PlacesDocument document) =>
        (document.Places ?? []).Select((place, at) => (place, at)).Where(entry => entry.place is not null)
            .Select(entry => (entry.place, $"places[{entry.at}]",
                entry.place.Id is { Length: > 0 } id ? $"place '{id}'" : $"the place at places[{entry.at}]",
                (IReadOnlyList<string>?)(entry.place.Id is { Length: > 0 } ? [entry.place.Id] : null)));
}
