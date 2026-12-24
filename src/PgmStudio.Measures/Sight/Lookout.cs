using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>What an attacker finds: the box looked for, the place beside it, and the ground a player sees it from.</summary>
/// <param name="Box">A goal, or the lowest courses of a wool room.</param>
/// <param name="Seat">Where a player stands at it.</param>
/// <param name="Ground">The walked ground, with floating pieces left out.</param>
/// <param name="Outlook">Open sky and the places that see it, walked from the seat.</param>
public sealed record Sought(BlockCuboid Box, WalkPlace Seat, WalkGround Ground, Outlook Outlook)
{
    /// <summary>The block over the seat, or null under open sky.</summary>
    public BlockPlace? Roof => Ground.RoofOver(Seat) is { } roof ? (Seat.X, roof, Seat.Z) : null;
}

/// <summary>How a goal or a wool room is seen and stood at.</summary>
public static class Lookout
{
    /// <summary>The courses of a wool room that are looked for, from its pad up.</summary>
    public const int RoomCourses = 3;

    /// <summary>The rise over the ground round it from which the level ground at a seat is counted.</summary>
    public const int RaisedFrom = 8;

    /// <summary>The walked ground roofed by no floating piece, or null where none is walked.</summary>
    public static WalkGround? Ground(Space space) => space.Ground is not { } walked ? null
        : space.Once("under sky", () => walked.Uncovered(HeightDifference.Floating(space.Record, blocks: 1)));

    /// <summary>What is looked for at a goal or wool room, or null where no player stands beside it.</summary>
    /// <param name="aim">Which walk leads to open sky and the places around.</param>
    public static Sought? Of(Space space, Subject subject, WalkAim aim = WalkAim.Reach)
    {
        if (space is not { World: { } world, Ground: not null } || Box(space.Record, subject) is not { } box) return null;
        return space.Once($"{nameof(Lookout)} {subject} {aim}", () =>
        {
            var ground = Ground(space)!;
            return new Held<Sought>(Walk.SeatBy(box, ground) is { } seat
                ? new Sought(box, seat, ground, Outlook.From(seat, ground, box, Sightline.Stops(world), aim)) : null);
        }).Value;
    }

    /// <summary>The walk to it from each place called <paramref name="from"/> of another team, those that reach it.</summary>
    public static IReadOnlyList<Approach> Approaches(Space space, Subject subject, string from) =>
        PlacedReadings.At(space, subject) is { } placed && Of(space, subject) is { } sought
            ? Walked(space, sought, space.Placed.Where(start => start.Word == from && !start.Beside(placed)), WalkAim.Reach) : [];

    /// <summary>The walk to what is sought from each of <paramref name="starts"/> that reaches it.</summary>
    /// <param name="aim">Which walk is taken.</param>
    public static IReadOnlyList<Approach> Walked(Space space, Sought sought, IEnumerable<Placed> starts, WalkAim aim)
    {
        var approaches = new List<Approach>();
        foreach (var spawn in starts)
        {
            if (Walk.Between(spawn.Seat, sought.Seat, sought.Ground, aim) is not { } way) continue;
            var hiders = new List<BlockPlace>();
            double? ahead = null, around = null;
            foreach (var glance in Sight.Along(way.Places, sought.Ground.BlocksPerCell, sought.Box, Sightline.Stops(space.World!)))
            {
                if (glance.Blocker is { } hider) hiders.Add(hider);
                else around ??= glance.Along;
                if (!glance.Ahead) continue;
                ahead = glance.Along;
                break;
            }
            approaches.Add(new Approach(spawn, way.Places, (int)Math.Round(Walk.Run(way.Places, sought.Ground.BlocksPerCell)[^1]), ahead, around, hiders));
        }
        return approaches;
    }

    /// <summary>How high its seat stands over the ground round it, or null where nothing is sought.</summary>
    public static SeatRise? Rise(Space space, Subject subject) =>
        Of(space, subject) is { } sought ? SeatRise.Of(sought.Box, sought.Seat, sought.Ground) : null;

    /// <summary>The box a player looks for: the lowest courses of a whole piece with a pad, else the subject.</summary>
    public static BlockCuboid? Box(WorldProvenance record, Subject subject)
    {
        if (subject.Piece is not { } piece) return null;
        if (subject.Part is not null || record.ChildrenOf(piece).Select(pad => record.LaidBox(pad.Id, StampParts.Pad)).FirstOrDefault(pad => pad is not null) is not { MinY: var floor })
            return Extent.Box(record, subject);
        var courses = CourseSet.Span(floor, floor + RoomCourses - 1);
        var cells = record.WholeOf(piece).Where(entry => !entry.Value.Intersect(courses).IsEmpty).Select(entry => entry.Key).ToList();
        return ColumnRect.Around(cells).Box(floor, floor + RoomCourses - 1);
    }

    private sealed record Held<T>(T? Value) where T : class;
}
