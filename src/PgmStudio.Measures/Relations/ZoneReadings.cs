using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

internal static class ZoneReadings
{
    internal static IEnumerable<Reading>? OverVoid(Space space, Subject subject, Other? against, int broken) =>
        EachPiece(space, piece => BuildZones.OverVoid(space, piece) is var over
            ? At(piece.First(), over > 0, $"{over} of {piece.Count} columns over void") : null!);

    internal static IEnumerable<Reading>? Corners(Space space, Subject subject, Other? against, int broken) =>
        BuildZones.Pieces(space).Count < 2 ? null
        : BuildZones.Corners(space).Select(pair => At(pair.First.First(), false,
            $"meets the piece at {pair.Second.First().X},{pair.Second.First().Z} at a corner only"));

    internal static IEnumerable<Reading>? Reached(Space space, Subject subject, Other? against, int broken) =>
        space.Ground is null ? null : EachPiece(space, piece => BuildZones.Reached(space, piece) is { } beside
            ? At(piece.First(), true, $"a player walks from a spawn to beside it at {beside.X},{beside.Z}")
            : At(piece.First(), false, space.Walked.Count == 0 ? "no spawn has ground to stand on" : "no spawn reaches it on foot without placing a block"));

    internal static IEnumerable<Reading>? ToRooms(Space space, Subject subject, Other? against, int broken) => space.Drawn ? RegionReadings.MiddleOffRooms(space, against!) : EachPiece(space, piece =>
    {
        var starts = Rooms(space, against!, PlayRole.Start).ToList();
        var touching = starts.Count(room => ShapeRelation.Of(piece, room).Gap == 0);
        var middle = BuildZones.Between(space, piece);
        var near = middle ? Rooms(space, against!, PlayRole.Goal).Select(room => ShapeRelation.Of(piece, room).Gap).Cast<int?>().Min() : null;
        string?[] says =
        [
            touching > 0 ? $"touches {touching} spawn room{(touching == 1 ? "" : "s")} with no void between" : starts.Count > 0 ? "touches no spawn room" : null,
            near is { } blocks ? $"comes {blocks} blocks from a wool room" : null,
        ];
        return At(piece.First(), touching == 0, says.OfType<string>().ToList() is { Count: > 0 } said ? string.Join("; ", said) : "it has no room to keep clear of", near);
    });

    private static IEnumerable<Columns> Rooms(Space space, Other named, PlayRole role) =>
        space.Stood.Where(place => place.Role == role && named.Subjects.Any(room => room.Word == place.Word)).Select(place => place.Word).Distinct()
            .SelectMany(word => BuildZones.Rooms(space, word));

    internal static IEnumerable<Reading>? Slits(Space space, Subject subject, Other? against, int broken)
    {
        if (BuildZones.Pieces(space).Count == 0) return null;
        var gaps = BuildZones.Slits(space);
        return
        [
            gaps.Count == 0 ? At(space.Zones.Zone.Min(), true, "every coast beside a zone reaches it")
                : At((gaps[0].Patch.Bounds.MinX, gaps[0].Patch.Bounds.MinZ), true, string.Join("; ", gaps.Select(gap => (gap.Width, Box: gap.Patch.Bounds)).Select(gap =>
                    $"void up to {gap.Width} blocks wide at x {gap.Box.MinX} to {gap.Box.LastX}, z {gap.Box.MinZ} to {gap.Box.LastZ}")), gaps.Min(gap => gap.Width)),
        ];
    }

    internal static IEnumerable<Reading>? Pits(Space space, Subject subject, Other? against, int broken)
    {
        if (BuildZones.Judged(space) is not { } zones) return null;
        var pits = Extent.Pits(space.World!, space.Record, zones.Floor);
        return pits.Count == 0 ? null : pits.Select(pit => pit.Count(cell => zones.Zone.Contains(cell)) is var zoned
            ? At(pit.First(), zoned == 0 || zoned == pit.Count, $"{zoned} of the pit's {pit.Count} columns in the build zone") : null!);
    }

    internal static IEnumerable<Reading>? Crossed(Space space, Subject subject, Other? against, int broken)
    {
        if (BuildZones.Front(space) is not { } front) return null;
        if (front.Joined) return [At(front.At(front.Front.Min), true, "the halves are joined by ground")];
        if (front.IslandEnds is { } ends && front.Pieces > 0 && ends.Within(ZoneFront.EndSlack)) return [At(front.At(front.Zone.Min), true, "the zone ends with the mid island")];
        var open = front.Crossings.Count == 0 ? front.Front : front.Crossings.MaxBy(crossing => crossing.Rows.Length).Rows;
        return
        [
            At(front.At(open.Min), true, $"ground and zones span {front.Crossed:P0} of the front {front.Words(front.Front)}"
                + (front.Pieces > 0 ? $", the zone {front.Words(front.Zone)}" : ", no zone"), Math.Round(front.Crossed, 3)),
        ];
    }

    internal static IEnumerable<Reading>? OpenFront(Space space, Subject subject, Other? against, int broken) => StraightFronts.Of(space) is not { Count: > 0 } fronts ? null : fronts.Select(front =>
        new Reading(Value: front.Open.Count, Where: [.. (front.Open.IsEmpty ? Columns.Of(front.Coast) : front.Open).Select(space.OverGround)], Subject: Subject.Map,
            Says: $"the straight coast from ({front.Coast.MinX}, {front.Coast.MinZ}) to ({front.Coast.LastX}, {front.Coast.LastZ}) is {Wording.Count(front.Coast.Area, "block")} long, "
                + $"and {Wording.Count(front.Open.Count, "block")} of it in a row face land across no zone"));

    private static IEnumerable<Reading>? EachPiece(Space space, Func<Columns, Reading> read) =>
        BuildZones.Pieces(space) is { Count: > 0 } pieces ? pieces.Select(read) : null;

    private static Reading At(Column cell, bool holds, string says, double? value = null) =>
        new(holds, value, [(cell.X, 0, cell.Z)], says, Subject: Subject.Map);
}
