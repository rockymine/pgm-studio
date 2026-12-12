using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Analysis.Playability;

/// <summary>One face of a wool room and how much of it meets the void.</summary>
/// <param name="Side"><c>north</c>, <c>east</c>, <c>south</c> or <c>west</c>.</param>
/// <param name="Share">The share of the columns along the face that meet a void column within
/// <see cref="WoolRooms.Reach"/> blocks straight out.</param>
public sealed record RoomFace(string Side, double Share)
{
    /// <summary>Whether the face is on the void: half its columns or more meet it.</summary>
    public bool OnVoid => Share >= 0.5;
}

/// <summary>
/// What a wool room is judged on beyond what every goal is: how many of its faces are on the void, and whether
/// ground buries it outside an enclosure. A room with two faces on the void is a corner a defence holds; a room
/// with ground on three or four sides is reached from everywhere. A room under the ground is played only inside
/// an enclosure, whose ways in are built for it.
/// </summary>
public static class WoolRooms
{
    /// <summary>How far out from a face the void has to start for the face to be on it, in blocks: the wall and
    /// a step.</summary>
    public const int Reach = 3;

    /// <summary>The fewest faces on the void a wool room may have.</summary>
    public const int FacesOnVoidLeast = 2;

    /// <summary>The four faces of the room whose footprint runs from (<paramref name="minX"/>,
    /// <paramref name="minZ"/>) to (<paramref name="maxX"/>, <paramref name="maxZ"/>), each walked straight out
    /// column by column. <paramref name="isVoid"/> says whether a column holds nothing a player stands on.</summary>
    public static IReadOnlyList<RoomFace> Faces(int minX, int minZ, int maxX, int maxZ, Func<int, int, bool> isVoid)
    {
        double Share(IEnumerable<(int X, int Z)> span, (int X, int Z) step)
        {
            var columns = span.ToList();
            var meet = columns.Count(column => Enumerable.Range(1, Reach)
                .Any(blocks => isVoid(column.X + step.X * blocks, column.Z + step.Z * blocks)));
            return Math.Round((double)meet / columns.Count, 2);
        }

        var alongX = Enumerable.Range(minX, maxX - minX + 1);
        var alongZ = Enumerable.Range(minZ, maxZ - minZ + 1);
        return
        [
            new("north", Share(alongX.Select(x => (x, minZ)), (0, -1))),
            new("east", Share(alongZ.Select(z => (maxX, z)), (1, 0))),
            new("south", Share(alongX.Select(x => (x, maxZ)), (0, 1))),
            new("west", Share(alongZ.Select(z => (minX, z)), (-1, 0))),
        ];
    }

    /// <summary>The findings of one wool room outside an enclosure (one inside is played as the enclosure was
    /// built): <see cref="LayoutRules.WoolRoomOnGround"/> where fewer than
    /// <see cref="FacesOnVoidLeast"/> faces are on the void, and <see cref="LayoutRules.WoolRoomBuried"/> where it
    /// is more than <see cref="GoalSight.SkyWalkMost"/> blocks from open sky. <paramref name="enclosures"/> holds
    /// each column's span of the courses an enclosure laid; a room is inside one where, in its seat's column or
    /// any column of its footprint, that span reaches from the room's floor to its top.</summary>
    public static IEnumerable<Finding> Check(GoalRead read, IReadOnlyList<RoomFace> faces, WalkGround ground,
        Func<int, int, int, string?> causeAt, IReadOnlyDictionary<(int X, int Z), (int Floor, int TopCourse)> enclosures)
    {
        var room = read.Goal;
        var box = room.Box;
        var named = $"the wool room of team '{room.Owner}' from ({box.MinX}, {box.MinY}, {box.MinZ}) to "
                    + $"({box.MaxX}, {box.MaxY}, {box.MaxZ})";

        var roof = read.Seat is null ? null : read.Roof(ground);
        var by = roof is { } at ? causeAt(at.X, at.Y, at.Z) : null;
        bool Encloses(int x, int z) => enclosures.TryGetValue((x, z), out var span)
                                       && span.Floor <= box.MinY && span.TopCourse >= box.MaxY;
        var enclosed = (read.Seat is { } seat && Encloses(seat.X, seat.Z))
                       || Enumerable.Range(box.MinX, box.Width).Any(x =>
                           Enumerable.Range(box.MinZ, box.Depth).Any(z => Encloses(x, z)));

        var onVoid = faces.Where(face => face.OnVoid).Select(face => face.Side).ToList();
        if (!enclosed && onVoid.Count < FacesOnVoidLeast)
            yield return new Finding(LayoutRules.WoolRoomOnGround,
                $"{named} has {onVoid.Count} faces on the void"
                + (onVoid.Count == 0 ? "" : $" ({string.Join(", ", onVoid)})")
                + $", and ground lies within {Reach} blocks of the "
                + string.Join(", ", faces.Where(face => !face.OnVoid).Select(face => face.Side)) + " faces",
                Severity.Complaint, Subjects: [room.Name],
                Measured: new Measurement(onVoid.Count, Low: FacesOnVoidLeast));

        if (enclosed || read.Seat is null || (read.SkyWalk is { } sky && sky <= GoalSight.SkyWalkMost)) yield break;
        yield return new Finding(LayoutRules.WoolRoomBuried,
            (read.SkyWalk is { } walked
                ? $"{named} is {walked} blocks of walking distance from open sky"
                : $"{named} has no open sky within walking distance")
            + (roof is { } over ? $", roofed at ({over.X}, {over.Y}, {over.Z})" + (by is null ? "" : $" by {by}") : ""),
            Severity.Complaint, Subjects: [room.Name],
            Measured: read.SkyWalk is { } measured ? new Measurement(measured, High: GoalSight.SkyWalkMost) : null);
    }

    /// <summary>Whether a build step is part of an enclosure: the steps an enclosure lays are named
    /// <c>enclose</c> and the enclosure's id.</summary>
    public static bool Enclosed(string step) => step.StartsWith("enclose ", StringComparison.Ordinal);
}
