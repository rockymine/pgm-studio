using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>The build zone of a map where players build only over void; every answer is empty on any other map.</summary>
public static class BuildZones
{
    /// <summary>Each run of touching zone columns.</summary>
    public static IReadOnlyList<Columns> Pieces(Space space) =>
        Judged(space) is null ? []
        : Stated(space);

    /// <summary>Each run of touching columns of the stated zone, on a drawn map too.</summary>
    public static IReadOnlyList<Columns> Stated(Space space) =>
        space.Once(nameof(Stated), () => Columns.Of(space.Zones.Zone.Select(cell => (Column)cell)).Components());

    /// <summary>How many columns of a zone piece lie over void.</summary>
    public static int OverVoid(Space space, Columns piece) =>
        piece.Count(cell => Extent.Void(space, cell));

    /// <summary>Each two zone pieces that meet at a corner alone.</summary>
    public static IReadOnlyList<(Columns First, Columns Second)> Corners(Space space)
    {
        var pieces = Pieces(space);
        return
        [
            .. pieces.SelectMany((first, index) => pieces.Skip(index + 1).Select(second => (first, second)))
                .Where(pair => ShapeRelation.Of(pair.first, pair.second).Contact == ShapeContact.Corner),
        ];
    }

    /// <summary>A column of the piece, or beside it, reached from a spawn on foot, or null.</summary>
    public static Column? Reached(Space space, Columns piece)
    {
        var walked = space.Once("walked cells", () => space.Walked.Select(place => (Column)place.Cell).ToHashSet());
        return piece.Where(cell => walked.Contains(cell) || cell.Beside().Any(walked.Contains)).Select(cell => (Column?)cell).FirstOrDefault();
    }

    /// <summary>The middle zone against the front the coasts offer, or null where it is not read.</summary>
    public static ZoneFront.Reading? Front(Space space) =>
        Judged(space) is { } zones ? space.Once(nameof(Front), () => new Known(
            Extent.Front(space.World!, space.Record, zones.Zone, zones.First, zones.Second, zones.Floor))).Front : null;

    /// <summary>Every strip of void nobody may build in, from a coast to a zone or a wool's room, largest first.</summary>
    public static IReadOnlyList<ZoneGaps.Gap> Slits(Space space) =>
        Judged(space) is not { } zones ? []
        : ZoneGaps.Of(Extent.GridOf(space.World!, space.Record,
                (space.Stated.Wools ?? []).SelectMany(wool => space.Standing!.RoomOf(wool)).Concat(zones.Zone).ToHashSet(), zones.Floor),
            cell => !Extent.Void(space, cell));

    /// <summary>Whether a piece holds ground nearer to either of two teams.</summary>
    public static bool Between(Space space, Columns piece)
    {
        var (first, second) = (space.Zones.First, space.Zones.Second);
        if (first.Count == 0 || second.Count == 0) return false;
        var sides = piece.Select(cell => Math.Sign(Nearest(first, cell) - Nearest(second, cell))).ToHashSet();
        return sides.Contains(-1) && sides.Contains(1);
    }

    /// <summary>The columns of each room of <paramref name="kind"/>.</summary>
    public static IReadOnlyList<Columns> Rooms(Space space, string kind) =>
        space.Once($"{nameof(Rooms)} {kind}", () => (IReadOnlyList<Columns>)
            [.. Subject.Pieces(space.Record, kind).Select(room => Columns.Of(space.Record.WholeOf(room).Keys.Select(cell => (Column)cell)))]);

    internal static ZoneStatements? Judged(Space space) => space is { World: not null, Zones: { OverVoid: true } zones } ? zones : null;

    private static double Nearest(IReadOnlyList<(double X, double Z)> points, Column cell) =>
        points.Min(point => Polyline.Length([cell.Centre, [point.X, point.Z]]));

    private sealed record Known(ZoneFront.Reading? Front);
}
