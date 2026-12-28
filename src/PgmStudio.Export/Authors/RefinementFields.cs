using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Authors;

/// <summary>An id a refinement states, with the ids it is held to.</summary>
/// <param name="Key">The field of the refinement, one of <see cref="RefinementFields.Named"/>.</param>
/// <param name="Path">The path of the statement, as an answer names it.</param>
/// <param name="Owner">What the statement belongs to, as a message names it.</param>
/// <param name="Id">The id stated.</param>
/// <param name="Known">The ids there are.</param>
/// <param name="Subjects">The ids the fault is about.</param>
public sealed record NamedId(string Key, string Path, string Owner, string? Id, IReadOnlyCollection<string> Known, IReadOnlyList<string>? Subjects = null);

/// <summary>The layers a refinement adds to a layout.</summary>
/// <param name="Existing">The ids of the layers the layout has.</param>
/// <param name="Added">The id of each layer in <c>addLayers</c>.</param>
public sealed record AddedLayers(IReadOnlyCollection<string> Existing, IReadOnlyList<string?> Added);

/// <summary>One point edit of a refinement.</summary>
/// <param name="Path">The path of the edit.</param>
/// <param name="Shape">The id of the shape it edits.</param>
/// <param name="Targets">How many targets it states.</param>
public sealed record PointEdit(string Path, string Shape, int Targets);

/// <summary>The checked fields of a refinement.</summary>
public static class RefinementFields
{
    private const string Document = "refinement";

    /// <summary>A material used by name.</summary>
    public const string Use = "use";

    /// <summary>A library entry used by name or number.</summary>
    public const string Library = "library";

    /// <summary>The layer a shape is added to.</summary>
    public const string ShapeLayer = "addShapes[].layer";

    /// <summary>The fields that name an id.</summary>
    public static IReadOnlyList<FieldRow<NamedId>> Named { get; } =
    [
        Names("themeById", "shape", SourceRules.NamesNothing, Severity.Complaint, "layout"),
        Names("shapePropsById", "shape", SourceRules.NamesNothing, Severity.Complaint, "layout"),
        Names("outlines", "shape or piece", SourceRules.NamesNothing, Severity.Complaint, "layout"),
        Names("editShapes", "shape, piece or modifier", SourceRules.NamesNothing, Severity.Complaint, "layout"),
        Names("bend", "shape, piece or modifier", SourceRules.NamesNothing, Severity.Complaint, "layout"),
        Names(ShapeLayer, "layer", SourceRules.NamesNothing, Severity.Complaint, "layout"),
        Names(Use, "material", SourceRules.UsesNoMaterial, Severity.Refusal, "refinement"),
        Names(Library, "library entry", SourceRules.NamesNoLibraryEntry, Severity.Refusal, "library"),
    ];

    /// <summary>The ids of added layers.</summary>
    public static IReadOnlyList<FieldRow<AddedLayers>> Layers { get; } =
    [
        new FieldRow<AddedLayers, string?>(Document, "addLayers[].id", "id", SourceRules.LayerStatedTwice, Severity.Refusal,
            new OwnId(), layers => layers.Added.Select((id, at) =>
                new FieldPlace<string?>($"addLayers[{at}].id", id, $"`addLayers[{at}]`", id is { Length: > 0 } ? [id] : null)),
            MustState: true, Ids: layers => [.. layers.Existing, .. layers.Added.OfType<string>()]),
    ];

    /// <summary>What a point edit edits.</summary>
    public static IReadOnlyList<FieldRow<PointEdit>> Edits { get; } =
    [
        new FieldRow<PointEdit, double?>(Document, "editShapes[]", "targets", SourceRules.EditStatesNoIndex, Severity.Refusal,
            new NumberIn("targets", Least: 1, Most: 1), edit => [new(edit.Path, edit.Targets, $"point edit `{edit.Path}`", [edit.Shape])],
            Reason: "a target is `after`, `index`, `remove` or `pulls`"),
    ];

    private static FieldRow<NamedId> Names(string key, string noun, string rule, Severity verdict, string home) =>
        new FieldRow<NamedId, string?>(Document, key, noun, rule, verdict, new StatedId(home),
            named => named.Key == key ? [new(named.Path, named.Id, named.Owner, named.Subjects)] : [], Ids: named => named.Known);
}
