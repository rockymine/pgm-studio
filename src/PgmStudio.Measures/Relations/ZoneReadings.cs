using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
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

    internal static IEnumerable<Reading>? ToRooms(Space space, Subject subject, Other? against, int broken) => space.Drawn ? RegionReadings.OffRooms(space, subject, against!) : EachPiece(space, piece =>
    {
        var touching = BuildZones.Rooms(space, PieceKinds.Spawn).Count(room => ShapeRelation.Of(piece, room).Gap == 0);
        var middle = BuildZones.Between(space, piece);
        var near = middle ? BuildZones.Rooms(space, PieceKinds.WoolRoom).Select(room => ShapeRelation.Of(piece, room).Gap).Cast<int?>().Min() : null;
        var says = new[]
        {
            touching > 0 ? $"touches {touching} spawn room{(touching == 1 ? "" : "s")} with no void between" : "touches no spawn room",
            near is { } blocks ? $"comes {blocks} blocks from a wool room" : null,
        };
        return At(piece.First(), touching == 0, string.Join("; ", says.OfType<string>()), near);
    });

    internal static IEnumerable<Reading>? Slits(Space space, Subject subject, Other? against, int broken)
    {
        if (BuildZones.Pieces(space).Count == 0) return null;
        var gaps = BuildZones.Slits(space);
        return
        [
            gaps.Count == 0 ? At(space.Zones.Zone.Min(), true, "every coast beside a zone reaches it")
                : At((gaps[0].MinX, gaps[0].MinZ), true, string.Join("; ", gaps.Select(gap =>
                    $"void up to {gap.Width} blocks wide at x {gap.MinX} to {gap.MaxX}, z {gap.MinZ} to {gap.MaxZ}")), gaps.Min(gap => gap.Width)),
        ];
    }

    internal static IEnumerable<Reading>? Pits(Space space, Subject subject, Other? against, int broken)
    {
        if (BuildZones.Judged(space) is not { } zones) return null;
        var pits = Extent.Pits(space.World!, space.Record, zones.Floor);
        return pits.Count == 0 ? null : pits.Select(pit => pit.Count(cell => zones.Zone.Contains(cell)) is var zoned
            ? At(pit.First(), zoned == 0 || zoned == pit.Count, $"{zoned} of the pit's {pit.Count} columns in the build zone") : null!);
    }

    internal static IEnumerable<Reading>? Ends(Space space, Subject subject, Other? against, int broken)
    {
        if (BuildZones.Front(space) is not { } front) return null;
        if (front.Joined) return [At(front.At(front.Zone.Min), true, "the halves are joined by ground")];
        var (low, high) = (Off(front, front.Ends.Low, front.IslandEnds?.Low), Off(front, front.Ends.High, front.IslandEnds?.High));
        return
        [
            At(front.At(low >= broken || high < broken ? front.Zone.Min : front.Zone.Max - 1), true,
                $"zone {front.Words(front.Zone)} on a front {front.Words(front.Front)}, ends inset {front.Ends.Low} and {front.Ends.High}"
                + (front.Island is { } island ? $", mid island {front.Words(island)}" : ""), Math.Max(low, high)),
        ];
    }

    internal static IEnumerable<Reading>? Crossings(Space space, Subject subject, Other? against, int broken)
    {
        if (BuildZones.Front(space) is not { Joined: false } front) return null;
        var offered = front.Crossings.Where(crossing => crossing.Rows.Length >= broken).ToList();
        return
        [
            offered.Count == 0 ? At(front.At(front.Zone.Min), true, "no coasts face each other across open void")
                : At(front.At(offered[0].Rows.Min), true, string.Join("; ", offered.Select(crossing =>
                    $"{crossing.Rows.Length} rows {front.Words(crossing.Rows)} face across {crossing.Gap} blocks")), offered.Max(crossing => crossing.Rows.Length)),
        ];
    }

    private static int Off(ZoneFront.Reading front, int inset, int? island)
    {
        var end = inset <= ZoneFront.EndShare * front.Front.Length ? 0 : inset;
        return island is { } edge ? Math.Min(end, Math.Abs(edge)) : end;
    }

    private static IEnumerable<Reading>? EachPiece(Space space, Func<Columns, Reading> read) =>
        BuildZones.Pieces(space) is { Count: > 0 } pieces ? pieces.Select(read) : null;

    private static Reading At((int X, int Z) cell, bool holds, string says, double? value = null) =>
        new(holds, value, [(cell.X, 0, cell.Z)], says, Subject: Subject.Map);
}
