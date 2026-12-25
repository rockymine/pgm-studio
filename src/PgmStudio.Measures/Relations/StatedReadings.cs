using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

internal static class StatedReadings
{
    internal static IEnumerable<Reading>? ToMiddleLine(Space space, Subject subject, Other? against, int broken)
    {
        if (MiddleLines.Nearest(space) is not var (at, line)) return null;
        var (off, (footX, footZ)) = (line.Away(at.X, at.Z), line.Foot(at.X, at.Z));
        var stands = Column.Holding(at.X, at.Z);
        return [new(Value: off, Where: [(stands.X, (int)at.Y, stands.Z)],
            Says: FormattableString.Invariant(
                $"the observer at ({at.X:0.#}, {at.Z:0.#}) is {off:0.#} blocks off the middle line; ({footX:0.#}, {footZ:0.#}) is on it"))];
    }

    internal static IEnumerable<Reading>? Longest(Space space, Subject subject, Other? against, int broken) =>
        Of(space, subject, Extent.Longest, "{0} blocks on its longest side");

    internal static IEnumerable<Reading>? Length(Space space, Subject subject, Other? against, int broken) =>
        Of(space, subject, rect => Extent.Length(rect), "{0} blocks long");

    internal static IEnumerable<Reading>? Breadth(Space space, Subject subject, Other? against, int broken) =>
        Of(space, subject, rect => Extent.Breadth(rect), "{0} blocks across");

    internal static IEnumerable<Reading>? Height(Space space, Subject subject, Other? against, int broken) =>
        Of(space, subject, Extent.Height, "{0} blocks high");

    internal static IEnumerable<Reading>? Covered(Space space, Subject subject) =>
        Of(space, subject, rect => rect.Covered, "{0} columns covered");

    internal static IEnumerable<Reading>? OverGround(Space space, Subject subject, Other? against, int broken) =>
        against?.Word == LayoutRoles.BuildCeiling ? CeilingOverGround(space) : Of(space, subject, HeightDifference.OverGround, "{0} blocks over the ground");

    private static IEnumerable<Reading>? CeilingOverGround(Space space) =>
        space.Standing is not { MeasuredCeiling: { } measured, Intent.Build.MaxHeight: { } stated } ? null
            : [new(Value: stated - (measured - BuildCeiling.OverGround), Where: [],
                Says: $"the stated build ceiling y{stated} lies {stated - (measured - BuildCeiling.OverGround)} blocks over the mean ground at y{measured - BuildCeiling.OverGround}")];

    internal static IEnumerable<Reading>? OfTops(Space space, Subject subject, Other? against, int broken) =>
        Between(space, subject, against, HeightDifference.OfTops, "it ends {0} blocks over the {1}");

    internal static IEnumerable<Reading>? ToEdge(Space space, Subject subject, Other? against, int broken) =>
        Between(space, subject, against, (rect, other) => Distance.ToEdge(rect, other), "{0} blocks from the edge of the {1}");

    internal static IEnumerable<Reading>? Behind(Space space, Subject subject, Other? against, int broken) =>
        space.Mirror is not { } mirror ? null
            : Between(space, subject, against, (rect, other) => Distance.Behind(rect, other, mirror), "")?.Select(read => read with { Says = Behind(space.Layout!.At(read.Against!.Value), read) });

    private static string Behind(StatedRect region, Reading read)
    {
        var middle = Distance.LongerAlongZ(region) ? $"z {region.Middle.Z}" : $"x {region.Middle.X}";
        return FormattableString.Invariant($"{Math.Abs(Math.Round(read.Value!.Value, 2))} blocks {(read.Value < 0 ? "in front of" : "behind")} the middle of the {read.Against?.Word}, which is taken along its longer side at {middle}");
    }

    private static IEnumerable<Reading>? Of(Space space, Subject subject, Func<StatedRect, double> read, string words) =>
        space.Layout is { } layout && subject.Number is not null ? [Taken(read(layout.At(subject)), words, null)] : null;

    private static IEnumerable<Reading>? Between(Space space, Subject subject, Other? against, Func<StatedRect, StatedRect, double> read, string words) =>
        space.Layout is { } layout && subject.Number is not null && layout.Others(subject, against!.Word).ToList() is { Count: > 0 } others
            ? [Taken(read(layout.At(subject), layout.At(others[0])), words, others[0])] : null;

    private static Reading Taken(double value, string words, Subject? against) =>
        new(Value: value, Where: [], Says: string.Format(System.Globalization.CultureInfo.InvariantCulture, words, Math.Round(value, 2), against?.Word), Against: against);
}
