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

/// <summary>The four faces of a wool room and how much of each meets the void.</summary>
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
}
