using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

internal static class JointReadings
{
    internal static IEnumerable<Reading>? Overlap(Space space, Subject subject, Other? against, int broken) =>
        Each(space, subject, against, (one, other) => (Joints.Overlap(one.Rect, other.Rect), $"{Wording.Count(Joints.Overlap(one.Rect, other.Rect), "column")} shared"));

    internal static IEnumerable<Reading>? Shared(Space space, Subject subject, Other? against, int broken) =>
        Each(space, subject, against, (one, other) => Joints.Shared(one.Rect, other.Rect) is { } share
            ? (share, $"they touch over the share {share:0.##} of the shorter side") : null);

    internal static IEnumerable<Reading>? Ridges(Space space, Subject subject, Other? against, int broken) =>
        AtSide(space, subject, against, (one, other, side) =>
            (Joints.RidgesAlong(side, one.AlongX, other.AlongX), $"{Wording.Count(Joints.RidgesAlong(side, one.AlongX, other.AlongX), "ridge")} along the shared side"));

    internal static IEnumerable<Reading>? Length(Space space, Subject subject, Other? against, int broken) =>
        AtSide(space, subject, against, (one, _, side) => (Joints.Length(one.Rect, side), $"{Wording.Count(Joints.Length(one.Rect, side), "block")} along the shared side"));

    internal static IEnumerable<Reading>? Depth(Space space, Subject subject, Other? against, int broken) =>
        AtSide(space, subject, against, (_, other, side) => (Joints.Depth(other.Rect, side), $"{Wording.Count(Joints.Depth(other.Rect, side), "block")} back from it"));

    private static IEnumerable<Reading>? AtSide(Space space, Subject subject, Other? against, Func<StatedRect, StatedRect, Side, (double, string)?> read) =>
        Read(space, subject, against, (layout, other) => layout.WholeSide(subject, other) is { } side ? read(layout.At(subject), layout.At(other), side) : null);

    private static IEnumerable<Reading>? Each(Space space, Subject subject, Other? against, Func<StatedRect, StatedRect, (double, string)?> read) =>
        Read(space, subject, against, (layout, other) => read(layout.At(subject), layout.At(other)));

    private static IEnumerable<Reading>? Read(Space space, Subject subject, Other? against, Func<StatedLayout, Subject, (double Value, string Says)?> read)
    {
        if (space.Layout is not { } layout) return null;
        var readings = layout.Others(subject, against!.Word).Select(other => read(layout, other) is var (value, says)
            ? new Reading(Value: value, Where: [], Says: $"to {against.Word} {other.Number}, {says}", Against: other) : null).OfType<Reading>().ToList();
        return readings.Count > 0 ? readings : null;
    }
}
