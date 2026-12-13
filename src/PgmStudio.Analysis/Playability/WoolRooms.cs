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
/// it stands inside an enclosure. A room with two faces on the void is a corner a defence holds; a room with
/// ground on three or four sides is reached from everywhere. A room under the ground is played only inside an
/// enclosure, whose ways in are built for it.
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

    /// <summary>The finding of one wool room outside an enclosure (one inside is played as the enclosure was
    /// built): <see cref="LayoutRules.WoolRoomOnGround"/> where fewer than <see cref="FacesOnVoidLeast"/> faces
    /// are on the void. What every goal is judged on, a room included, is <see cref="GoalSight.Check"/>'s.</summary>
    public static IEnumerable<Finding> Check(GoalRead read, IReadOnlyList<RoomFace> faces,
        IReadOnlyDictionary<(int X, int Z), (int Floor, int TopCourse)> enclosures)
    {
        var room = read.Goal;
        var box = room.Box;
        var onVoid = faces.Where(face => face.OnVoid).Select(face => face.Side).ToList();
        if (InEnclosure(read, enclosures) || onVoid.Count >= FacesOnVoidLeast) yield break;
        yield return new Finding(LayoutRules.WoolRoomOnGround,
            $"the wool room of team '{room.Owner}' from ({box.MinX}, {box.MinY}, {box.MinZ}) to "
            + $"({box.MaxX}, {box.MaxY}, {box.MaxZ}) has {onVoid.Count} faces on the void"
            + (onVoid.Count == 0 ? "" : $" ({string.Join(", ", onVoid)})")
            + $", and ground lies within {Reach} blocks of the "
            + string.Join(", ", faces.Where(face => !face.OnVoid).Select(face => face.Side)) + " faces",
            Severity.Complaint, Subjects: [room.Name],
            Measured: new Measurement(onVoid.Count, Low: FacesOnVoidLeast));
    }

    /// <summary>Whether the room of <paramref name="read"/> stands inside an enclosure. <paramref name="enclosures"/>
    /// holds each column's span of the courses an enclosure laid; a room is inside one where, in its seat's column
    /// or any column of its footprint, that span reaches from the room's floor to its top.</summary>
    public static bool InEnclosure(GoalRead read, IReadOnlyDictionary<(int X, int Z), (int Floor, int TopCourse)> enclosures)
    {
        var box = read.Goal.Box;
        bool Encloses(int x, int z) => enclosures.TryGetValue((x, z), out var span)
                                       && span.Floor <= box.MinY && span.TopCourse >= box.MaxY;
        return (read.Seat is { } seat && Encloses(seat.X, seat.Z))
               || Enumerable.Range(box.MinX, box.Width).Any(x =>
                   Enumerable.Range(box.MinZ, box.Depth).Any(z => Encloses(x, z)));
    }

    /// <summary>Whether a build step is part of an enclosure: the steps an enclosure lays are named
    /// <c>enclose</c> and the enclosure's id.</summary>
    public static bool Enclosed(string step) => step.StartsWith("enclose ", StringComparison.Ordinal);
}
