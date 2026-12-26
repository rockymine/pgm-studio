using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>A placement of the dressing and how a message names it.</summary>
/// <param name="Prop">The placement.</param>
/// <param name="Named">Its id and its place in the list, in words.</param>
public sealed record StatedProp(PlacedProp Prop, string Named);

/// <summary>The checked fields of the outline a ground cover, a pool or a basin lies in.</summary>
public static class PropOutlineFields
{
    private const string Dressing = "dressing", Field = "props[].outline";

    private static readonly string[] Areas = [OutlineKinds.Rectangle, OutlineKinds.Polygon, OutlineKinds.Ellipse];

    /// <summary>Every checked field.</summary>
    public static IReadOnlyList<FieldRow<StatedProp>> Rows { get; } =
    [
        new FieldRow<StatedProp, object?>(Dressing, Field, "`outline`", DressingRules.UnreadableField, Severity.Refusal, new AnyValue(),
            stated => LiesInOutline(stated.Prop) ? [new FieldPlace<object?>("outline", OutlineOf(stated.Prop), stated.Named, [stated.Named])] : [], MustState: true),
        new FieldRow<StatedProp, string?>(Dressing, $"{Field}.type", "kind", DressingRules.UnreadableField, Severity.Refusal, new WordOf(Areas),
            stated => stated.Prop is FluidProp ? Outlined(stated).Select(at => new FieldPlace<string?>("outline.type", at.Outline.Type, at.Named, at.Subjects)) : []),
        .. OutlineFields.Rows<StatedProp>(
            new OutlineUse(Dressing, Field, [OutlineKinds.Point, .. Areas], DressingRules.UnreadableField, DressingRules.UnreadableField, Severity.Refusal,
                [OutlineKinds.Point, OutlineKinds.Polygon]), Outlined),
    ];

    /// <summary>The first fault of a placement's outline, or null.</summary>
    /// <param name="prop">The placement.</param>
    /// <param name="named">How a message names it.</param>
    public static Finding? Fault(PlacedProp prop, string named)
    {
        Finding Said(string field, string said) => new(DressingRules.UnreadableField, $"`{field}` of {named} {said}", Field: field, Subjects: [named]);
        if (prop is FluidProp { Shape: FluidShape.Channel, Outline: not null })
            return Said("outline", "is stated, and a channel is drawn along its `points`");
        if (prop is FluidProp { Shape: not FluidShape.Channel, Points.Count: > 0 } area)
            return Said("points", $"are stated, and a {area.Shape.ToString().ToLowerInvariant()} lies in its `outline`");
        if (prop is FluidProp { Ends: LineEnds.Tapered })
            return Said("ends", "is `tapered`, and a channel ends `square` or `round`");
        return FieldCheck.Of(Rows, new StatedProp(prop, named)).FirstOrDefault();
    }

    private static bool LiesInOutline(PlacedProp prop) => prop is FloraProp or FluidProp { Shape: not FluidShape.Channel };

    private static StatedOutline? OutlineOf(PlacedProp prop) => (prop as FloraProp)?.Outline ?? (prop as FluidProp)?.Outline;

    private static IEnumerable<OutlineAt> Outlined(StatedProp stated) =>
        LiesInOutline(stated.Prop) && OutlineOf(stated.Prop) is { } outline ? [new OutlineAt(outline, "outline", stated.Named, [stated.Named])] : [];
}
