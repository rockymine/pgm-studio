using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>Takes the plain sizes, heights and slopes of a built piece, or of a stated rectangle where that is asked.</summary>
internal static class BuiltReadings
{
    internal static IEnumerable<Reading>? LowestOver(Space space, Subject subject, Other? against, int broken) =>
        Stated(subject) ? StatedReadings.OfTops(space, subject, against, broken) : OverCeiling(space, subject, against, highest: false);

    internal static IEnumerable<Reading>? HighestOver(Space space, Subject subject, Other? against, int broken) => OverCeiling(space, subject, against, highest: true);

    internal static IEnumerable<Reading>? Height(Space space, Subject subject, Other? against, int broken) =>
        Stated(subject) ? StatedReadings.Height(space, subject, against, broken)
        : Extent.Tallest(space.Record, subject) is var tallest ? [new(Value: tallest, Says: $"{tallest} blocks in its tallest column")] : null;

    internal static IEnumerable<Reading>? OverTheGroundBeside(Space space, Subject subject, Other? against, int broken)
    {
        if (Extent.Box(space.Record, subject) is not { LastY: var top }) return null;
        var drops = HeightDifference.Beside(space.Record, subject).Where(drop => drop.Value < top).ToDictionary(drop => drop.Key, drop => drop.Value!.Value);
        return Most(drops, cell => top - drops[cell], "its top lies {0} blocks over the ground beside it at ({1}, {2})");
    }

    internal static IEnumerable<Reading>? CutAway(Space space, Subject subject, Other? against, int broken)
    {
        var piece = subject.OnePiece();
        var cut = HeightDifference.CutAway(space, subject);
        return Most(cut, cell => HeightDifference.OwnCourses(space, piece, cell).Highest + 1, "it cut away ground {0} blocks high over its top at ({1}, {2})");
    }

    internal static IEnumerable<Reading>? AirOver(Space space, Subject subject, Other? against, int broken)
    {
        var own = subject.BlocksIn(space.Record);
        var air = Cover.Over(space, subject, piece => Distance.Carries(space.Record, piece, against!)).Where(over => over.Value is not null).ToDictionary(over => over.Key, over => over.Value!.Value);
        if (air.Count == 0) return [];
        var least = air.Values.Min();
        var low = air.Where(over => over.Value == least).Select(over => over.Key).Order().ToList();
        return [new(Value: least, Where: [.. low.Select(cell => (cell.X, own[cell].Highest, cell.Z))],
            Says: $"{least} blocks of air over it at ({low[0].X}, {low[0].Z}) up to {Cover.Roof(space.Record, low[0].X, own[low[0]].Highest, low[0].Z, held => Distance.Carries(space.Record, held.Piece, against!))?.Held.Piece.Stated}")];
    }

    internal static IEnumerable<Reading>? Slope(Space space, Subject subject, Other? against, int broken)
    {
        if (space.Surface is not { } surface) return null;
        var footprint = Stated(subject) ? space.Layout?.At(subject).Rect : Extent.Box(space.Record, subject)?.Footprint;
        if (footprint is not { } rect || !surface.TryGetValue(rect.Centre, out var top)) return null;
        var degrees = HeightDifference.Slope(surface, rect);
        return [new(Value: degrees, Where: [(rect.Centre.X, top - 1, rect.Centre.Z)], Says: $"the ground at ({rect.Centre.X}, {rect.Centre.Z}) is inclined {degrees} degrees")];
    }

    internal static IEnumerable<Reading>? Rise(Space space, Subject subject, Other? against, int broken)
    {
        if (space.Surface is not { } surface || space.Layout?.At(subject) is not { } stated) return null;
        if (HeightDifference.Rise(surface, stated.Covers ?? PgmStudio.Geom.Columns.Of(stated.Rect.Cells())) is not { } rise) return null;
        return [new(Value: rise.Highest - rise.Lowest, Where: [rise.At], Says: $"the ground under it rises {Wording.Count(rise.Highest - rise.Lowest, "block")} to ({rise.At.X}, {rise.At.Z})")];
    }

    internal static IEnumerable<Reading>? Unfounded(Space space, Subject subject, Other? against, int broken) =>
        space.Surface is not { } surface ? null : Columns(space, subject, Cover.Unfounded(space.Record, subject, surface), "without ground under it");

    internal static IEnumerable<Reading>? FreeUnder(Space space, Subject subject, Other? against, int broken) =>
        space.World is not { } world ? null
        : [.. subject.BlocksIn(space.Record).OrderBy(column => column.Key)
            .Select(column => (At: new BlockPlace(column.Key.X, column.Value.Lowest, column.Key.Z), Free: Cover.Below(world, column.Key.X, column.Value.Lowest, column.Key.Z).Count))
            .Select(under => new Reading(Value: under.Free, Where: [under.At], Says: $"{Wording.Count(under.Free, "block")} of air under it"))];

    private static Reading[] Columns(Space space, Subject subject, IReadOnlyList<Column> found, string words)
    {
        var own = subject.BlocksIn(space.Record);
        return found.Count == 0 ? [] : [new(Value: found.Count, Where: [.. found.Select(cell => (cell.X, own[cell].Lowest, cell.Z))],
            Says: $"{Wording.Count(found.Count, "column")} {words}, the first at ({found[0].X}, {found[0].Z})")];
    }

    internal static IEnumerable<Reading>? Alone(Space space, Subject subject, Other? against, int broken)
    {
        if (Images.Alone(space, subject) is not { } alone) return null;
        var own = subject.BlocksIn(space.Record);
        return [new(Value: Math.Round((double)alone.Count / own.Count, 3), Where: [.. alone.Select(cell => (cell.X, own[cell].Highest, cell.Z))],
            Says: $"{alone.Count} of its {own.Count} columns have neither a copy of it nor equal ground at their image")];
    }

    internal static IEnumerable<Reading>? OutsideTheWorld(Space space, Subject map, Other? against, int broken) =>
        Extent.Outside(space.Record).Select(outside => new Reading(false, Subject: outside.Piece, Where: [outside.At],
            Says: $"it reaches y{outside.At.Y} at ({outside.At.X}, {outside.At.Z}) and none of it is built"));

    private static bool Stated(Subject subject) => subject is { Kind: SubjectKind.Region, Number: not null };

    private static IEnumerable<Reading>? OverCeiling(Space space, Subject subject, Other? against, bool highest)
    {
        if (against?.Word != LayoutRoles.BuildCeiling || space.Standing?.MaxHeight is not { } ceiling) return null;
        if (Extent.Box(space.Record, subject) is not { } box) return null;
        var (low, high) = HeightDifference.OverCourse(box, ceiling);
        var (value, course) = highest ? (high, box.LastY) : (low, box.MinY);
        return [new(Value: value, Says: $"its {(highest ? "highest" : "lowest")} block lies at y{course}, the build ceiling at y{ceiling}",
            Where: [.. subject.BlocksIn(space.Record).Where(column => column.Value.Contains(course)).Select(column => (column.Key.X, course, column.Key.Z)).Order()])];
    }

    private static IEnumerable<Reading>? Most(IReadOnlyDictionary<Column, int> heights, Func<Column, int> course, string words)
    {
        if (heights.Count == 0) return null;
        var most = heights.Values.Max();
        var at = heights.Where(height => height.Value == most).Select(height => height.Key).Order().ToList();
        return [new(Value: most, Where: [.. at.Select(cell => (cell.X, course(cell), cell.Z))], Says: string.Format(System.Globalization.CultureInfo.InvariantCulture, words, most, at[0].X, at[0].Z))];
    }
}
