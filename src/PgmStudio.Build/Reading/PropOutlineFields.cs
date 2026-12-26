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
    private const string Dressing = "dressing", Field = "props[].outline", Shallows = "props[].shallows";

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
        .. OutlineFields.Rows<StatedProp>(new OutlineUse(Dressing, Field, [.. Cover, .. Line], DressingRules.UnreadableField, DressingRules.UnreadableField,
            Severity.Refusal, Flat, ["square", "round", "tapered"]) { Rough = [.. Areas, .. Line] }, Outlined),
        new FieldRow<StatedProp, string?>(Dressing, $"{Field}.rough", "`rough` on a", DressingRules.UnreadableField, Severity.Refusal, new WordOf(["fluid"]),
            stated => stated.Prop is FloraProp { Outline.Rough: not null } ? [new FieldPlace<string?>("outline.rough", "flora", stated.Named, [stated.Named])] : []),
        new FieldRow<StatedProp, double?>(Dressing, Shallows, "`shallows`", DressingRules.UnreadableField, Severity.Refusal, new NumberIn("blocks", Least: 0),
            stated => ShallowsOf(stated, (fluid, _) => fluid.Shallows)),
        new FieldRow<StatedProp, string?>(Dressing, Shallows, "`shallows` on a", DressingRules.UnreadableField, Severity.Refusal, new WordOf(["pool"]),
            stated => ShallowsOf<string?>(stated, (_, shape) => shape)),
    ];

    /// <summary>The first refusal of the outline of <paramref name="prop"/>, or null.</summary>
    public static Finding? Fault(PlacedProp prop, string named) =>
        FieldCheck.Of(Rows, new StatedProp(prop, named)).FirstOrDefault(finding => finding.Severity == Severity.Refusal);

    /// <summary>What the outlines of the placements of a layout say that is built and does not look as stated.</summary>
    public static IReadOnlyList<Finding> Complaints(string layoutJson)
    {
        try
        {
            return [.. DressingScope.PropsOf(layoutJson).SelectMany(prop => FieldCheck.Of(Rows, new StatedProp(prop, $"prop '{prop.Id}'")))
                .Where(finding => finding.Severity == Severity.Complaint)];
        }
        catch (DressingParseException) { return []; }
    }

    private static IEnumerable<FieldPlace<TValue>> ShallowsOf<TValue>(StatedProp stated, Func<FluidProp, string, TValue> read) =>
        stated.Prop is FluidProp { Shallows: not null } fluid
            ? [new FieldPlace<TValue>("shallows", read(fluid, fluid.Shape.ToString().ToLowerInvariant()), stated.Named, [stated.Named])] : [];

    private static FieldRow<StatedProp, string?> TypeOf(string[] kinds, Func<PlacedProp, bool> drawn) =>
        new(Dressing, $"{Field}.type", "kind", DressingRules.UnreadableField, Severity.Refusal, new WordOf(kinds), stated =>
            drawn(stated.Prop) ? Outlined(stated).Select(at => new FieldPlace<string?>("outline.type", at.Outline.Type, at.Named, at.Subjects)) : []);

    private static StatedOutline? OutlineOf(PlacedProp prop) => (prop as FloraProp)?.Outline ?? (prop as FluidProp)?.Outline;

    private static IEnumerable<OutlineAt> Outlined(StatedProp stated) =>
        OutlineOf(stated.Prop) is { } outline ? [new OutlineAt(outline, "outline", stated.Named, [stated.Named])] : [];
}
