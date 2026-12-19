using PgmStudio.Analysis.Playability;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>The criteria that a wool room stands in a corner of the void and that the void starts at its walls.</summary>
public static class WoolRoomCriteria
{
    /// <summary>A wool room no enclosure roofs has at least two faces on the void, as <c>WL23</c> reads them.</summary>
    public const string WoolRoomInCorner = "woolRoomInCorner";

    /// <summary>No face of a wool room on the void has a strip players walk along before the void.</summary>
    public const string WoolRoomNotWalkedRound = "woolRoomNotWalkedRound";

    /// <summary>Every wool room criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<string> All = [WoolRoomInCorner, WoolRoomNotWalkedRound];

    /// <summary>Every wool room at fault: walls of faces on ground, or walked blocks beside faces on the void.</summary>
    /// <param name="reached">The places reached from a spawn.</param>
    public static IReadOnlyList<PieceJudgement> Judge(WorldProvenance record, IReadOnlySet<WalkPlace> reached)
    {
        var faults = new List<PieceJudgement>();
        var standing = reached.ToLookup(place => (place.X, place.Z));
        var rooms = record.Every.Select(entry => entry.Claim.Owner).OfType<StampId>()
            .Where(owner => owner.Kind == ThingKinds.WoolRoom).Distinct().OrderBy(owner => owner.ToString());
        foreach (var room in rooms)
        {
            var blocks = record.BlocksOf(room);
            if (blocks.Count == 0) continue;
            var (minX, maxX) = (blocks.Keys.Min(cell => cell.X), blocks.Keys.Max(cell => cell.X));
            var (minZ, maxZ) = (blocks.Keys.Min(cell => cell.Z), blocks.Keys.Max(cell => cell.Z));
            var floor = blocks.Values.Min(courses => courses.Lowest);
            if (blocks.Keys.Any(cell => record.StackAt(cell.X, cell.Z)
                    .Any(claim => claim.Owner?.Kind == ThingKinds.Enclosure && claim.Courses is { IsEmpty: false } held && held.Highest > floor)))
                continue;
            var faces = WoolRooms.Faces(minX, minZ, maxX, maxZ, (x, z) => IsVoid(record, x, z));
            if (faces.Count(face => face.OnVoid) < WoolRooms.FacesOnVoidLeast)
                faults.Add(new PieceJudgement(WoolRoomInCorner, room.ToString(), null,
                    [.. faces.Where(face => !face.OnVoid).SelectMany(face => Wall(face.Side, minX, minZ, maxX, maxZ))
                             .Select(cell => (cell.X, floor, cell.Z))]));
            var round = faces.Where(face => face.OnVoid)
                .SelectMany(face => Wall(face.Side, minX, minZ, maxX, maxZ)
                    .SelectMany(cell => Enumerable.Range(1, WoolRooms.Reach).Select(blocks => Out(face.Side, cell, blocks))))
                .SelectMany(cell => standing[cell]).Distinct()
                .Select(place => (place.X, place.Y - 1, place.Z)).ToList();
            if (round.Count > 0) faults.Add(new PieceJudgement(WoolRoomNotWalkedRound, room.ToString(), null, round));
        }
        return faults;
    }

    private static bool IsVoid(WorldProvenance record, int x, int z) =>
        record.StackAt(x, z).All(claim => claim.Courses is not { IsEmpty: false } held || held.Highest < 2);

    private static IEnumerable<(int X, int Z)> Wall(string side, int minX, int minZ, int maxX, int maxZ) => side switch
    {
        "north" => Enumerable.Range(minX, maxX - minX + 1).Select(x => (x, minZ)),
        "south" => Enumerable.Range(minX, maxX - minX + 1).Select(x => (x, maxZ)),
        "east" => Enumerable.Range(minZ, maxZ - minZ + 1).Select(z => (maxX, z)),
        _ => Enumerable.Range(minZ, maxZ - minZ + 1).Select(z => (minX, z)),
    };

    private static (int X, int Z) Out(string side, (int X, int Z) cell, int blocks) => side switch
    {
        "north" => (cell.X, cell.Z - blocks),
        "south" => (cell.X, cell.Z + blocks),
        "east" => (cell.X + blocks, cell.Z),
        _ => (cell.X - blocks, cell.Z),
    };
}
