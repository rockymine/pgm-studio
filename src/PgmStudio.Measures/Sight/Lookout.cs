using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>What an attacker finds: the box looked for, the place beside it, and the ground a player sees it from.</summary>
/// <param name="Box">A goal, or the lowest courses of a wool room.</param>
/// <param name="Seat">Where a player stands at it.</param>
/// <param name="Ground">The walked ground, with floating things left out.</param>
/// <param name="Outlook">Open sky and the places that see it, walked from the seat.</param>
public sealed record Sought(BlockCuboid Box, WalkPlace Seat, WalkGround Ground, Outlook Outlook)
{
    /// <summary>The block over the seat, or null under open sky.</summary>
    public BlockPlace? Roof => Ground.RoofOver(Seat) is { } roof ? (Seat.X, roof, Seat.Z) : null;
}

/// <summary>One attacking walk to what is sought.</summary>
/// <param name="From">The spawn it starts at.</param>
/// <param name="Length">Its length in blocks.</param>
/// <param name="Seen">The share walked when first in view, or null for never.</param>
/// <param name="Hiders">What hides it at each place before that.</param>
public sealed record Approach(Placed From, int Length, double? Seen, IReadOnlyList<BlockPlace> Hiders);

/// <summary>How a goal or a wool room is seen and stood at.</summary>
public static class Lookout
{
    /// <summary>The courses of a wool room that are looked for, from its pad up.</summary>
    public const int RoomCourses = 3;

    /// <summary>The rise over the ground round it from which the level ground at a seat is counted.</summary>
    public const int RaisedFrom = 8;

    /// <summary>What is looked for at a goal or wool room, or null where no player stands beside it.</summary>
    public static Sought? Of(Space space, Subject subject)
    {
        if (space is not { World: { } world, Ground: { } walked } || Box(space.Record, subject) is not { } box) return null;
        return space.Once($"{nameof(Lookout)} {subject}", () =>
        {
            var ground = space.Once("under sky", () => walked.Uncovered(HeightDifference.Floating(space.Record, blocks: 1)));
            return new Held<Sought>(Walk.SeatBy(box, ground) is { } seat
                ? new Sought(box, seat, ground, Outlook.From(seat, ground, box, Sightline.Stops(world), Walks.Aim(MeasureWay.FewestBlocksWalk))) : null);
        }).Value;
    }

    /// <summary>The walk to it from each thing called <paramref name="from"/> of another team, those that reach it.</summary>
    public static IReadOnlyList<Approach> Approaches(Space space, Subject subject, string from)
    {
        if (PlacedReadings.At(space, subject) is not { } placed || Of(space, subject) is not { } sought) return [];
        var approaches = new List<Approach>();
        foreach (var spawn in space.Placed.Where(start => start.Word == from && !start.Beside(placed)))
        {
            if (Walks.Between(spawn.Seat, sought.Seat, sought.Ground, MeasureWay.FewestBlocksWalk) is not { } way) continue;
            var hiders = new List<BlockPlace>();
            double? seen = null;
            foreach (var glance in Sight.Along(way.Places, sought.Ground.BlocksPerCell, sought.Box, Sightline.Stops(space.World!)))
            {
                if (glance.Blocker is { } hider) hiders.Add(hider);
                if (!glance.Ahead) continue;
                seen = glance.Along;
                break;
            }
            approaches.Add(new Approach(spawn, (int)Math.Round(Walk.Run(way.Places, sought.Ground.BlocksPerCell)[^1]), seen, hiders));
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
