using PgmStudio.Build.Lay;
using PgmStudio.Build.Sketch;
using PgmStudio.Criteria;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>The checked fields of a shape stating <c>operation: enclose</c>.</summary>
public static class EnclosureFields
{
    private const string Shape = "layers[].layout.shapes[]";

    /// <summary>Every checked field of an enclosing shape and of its entries.</summary>
    public static IReadOnlyList<FieldRow<DrawnShape>> Rows { get; } =
    [
        OfShape("clearance", "clearance", In(EnclosureLimits.LowerClearance), shape => shape.Clearance),
        OfShape("cover", "cover", In(EnclosureLimits.Cover), shape => shape.Cover),
        OfShape("through", "last part", new WordOf(Enclosure.Parts), shape => shape.Through),
        OfEntry("lip", "lip", In(EnclosureLimits.Lip), entry => entry.Lip),
        OfEntry("rise", "rise either way", In(EnclosureLimits.Rise), entry => entry.Rise is { } rise ? Math.Abs((double)rise) : null),
        OfEntry("place", "flat entry plate", In(EnclosureLimits.Plate), entry => entry.Place),
        OfEntry("cheeks", "cheek form", new WordOf(Enclosure.CheekForms), entry => entry.Cheeks),
        OfEntry("cheek_height", "cheek height", In(EnclosureLimits.CheekHeight), entry => entry.CheekHeight),
    ];

    /// <summary>Whether every field of a shape states what it takes.</summary>
    public static bool Read(SketchShape shape) => !Rows.Any(row => row.Of(new DrawnShape(shape, "")).Any());

    private static NumberIn In(Limit limit) => new("blocks", limit.Low, limit.High);

    private static FieldRow<DrawnShape> OfShape<TValue>(string field, string noun, FieldTakes<TValue> takes, Func<SketchShape, TValue> read) =>
        Of(field, noun, takes, drawn => [drawn.At(field, read(drawn.Shape))]);

    private static FieldRow<DrawnShape> OfEntry<TValue>(string field, string noun, FieldTakes<TValue> takes, Func<SketchEntry, TValue> read) =>
        Of($"entries[].{field}", noun, takes, drawn => (drawn.Shape.Entries ?? [])
            .Select((entry, index) => (Entry: entry, Index: index)).Where(stated => stated.Entry is not null)
            .Select(stated => drawn.At($"entries[{stated.Index}].{field}", read(stated.Entry))));

    private static FieldRow<DrawnShape, TValue> Of<TValue>(string field, string noun, FieldTakes<TValue> takes,
        Func<DrawnShape, IEnumerable<FieldPlace<TValue>>> places) =>
        new("layout", $"{Shape}.{field}", noun, SketchRules.PerVertexHeightUnread, Severity.Complaint, takes,
            drawn => drawn.Shape.Operation == ShapeOperations.Enclose ? places(drawn) : []);
}
