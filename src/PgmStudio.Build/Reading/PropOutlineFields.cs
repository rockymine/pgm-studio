using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>A placement of the dressing and how a message names it.</summary>
/// <param name="Prop">The placement.</param>
/// <param name="Named">Its id and its place in the list, in words.</param>
public sealed record StatedProp(PlacedProp Prop, string Named);

/// <summary>The checked fields of the outline a ground cover or a fluid is drawn with.</summary>
public static class PropOutlineFields
{
    private const string Dressing = "dressing", Field = "props[].outline";

    private static readonly string[] Line = [OutlineKinds.Polyline], Areas = [OutlineKinds.Rectangle, OutlineKinds.Polygon, OutlineKinds.Ellipse],
        Cover = [OutlineKinds.Point, .. Areas], Flat = [OutlineKinds.Point, OutlineKinds.Polygon, OutlineKinds.Polyline];

    /// <summary>Every checked field.</summary>
    public static IReadOnlyList<FieldRow<StatedProp>> Rows { get; } =
    [
        new FieldRow<StatedProp, object?>(Dressing, Field, "`outline`", DressingRules.UnreadableField, Severity.Refusal, new AnyValue(),
            stated => stated.Prop is FloraProp or FluidProp ? [new FieldPlace<object?>("outline", OutlineOf(stated.Prop), stated.Named, [stated.Named])] : [], MustState: true),
        TypeOf(Line, prop => prop is FluidProp { Shape: FluidShape.Channel }),
        TypeOf(Areas, prop => prop is FluidProp { Shape: not FluidShape.Channel }),
        TypeOf(Cover, prop => prop is FloraProp),
        .. OutlineFields.Rows<StatedProp>(
            new OutlineUse(Dressing, Field, [.. Cover, .. Line], DressingRules.UnreadableField, DressingRules.UnreadableField, Severity.Refusal, Flat, ["square", "round"]), Outlined),
    ];

    /// <summary>The first fault of a placement's outline, or null.</summary>
    /// <param name="prop">The placement.</param>
    /// <param name="named">How a message names it.</param>
    public static Finding? Fault(PlacedProp prop, string named) => FieldCheck.Of(Rows, new StatedProp(prop, named)).FirstOrDefault();

    private static FieldRow<StatedProp, string?> TypeOf(string[] kinds, Func<PlacedProp, bool> drawn) =>
        new(Dressing, $"{Field}.type", "kind", DressingRules.UnreadableField, Severity.Refusal, new WordOf(kinds), stated =>
            drawn(stated.Prop) ? Outlined(stated).Select(at => new FieldPlace<string?>("outline.type", at.Outline.Type, at.Named, at.Subjects)) : []);

    private static StatedOutline? OutlineOf(PlacedProp prop) => (prop as FloraProp)?.Outline ?? (prop as FluidProp)?.Outline;

    private static IEnumerable<OutlineAt> Outlined(StatedProp stated) =>
        OutlineOf(stated.Prop) is { } outline ? [new OutlineAt(outline, "outline", stated.Named, [stated.Named])] : [];
}
