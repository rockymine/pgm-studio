using PgmStudio.Analysis.Playability;
using PgmStudio.Build.Stamping;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>How a monument or core is found: open sky near it, ground and attackers that see it, level ground round it, no thing over it.</summary>
public static class GoalSightCriteria
{
    /// <summary>A player walks from the goal to open sky within <see cref="GoalSight.SkyWalkMost"/> blocks (OB40).</summary>
    public const string GoalNearOpenSky = "goalNearOpenSky";

    /// <summary>At least <see cref="GoalSight.SeenFromLeast"/> of the ground within its reach sees the goal (OB41).</summary>
    public const string GoalSeenAround = "goalSeenAround";

    /// <summary>Every attacking team sees the goal ahead within <see cref="GoalSight.SeenAheadBy"/> of its walk (OB42).</summary>
    public const string GoalFoundEarly = "goalFoundEarly";

    /// <summary>A goal raised <see cref="GoalSight.RaisedFrom"/> blocks or more has <see cref="GoalSight.PlatformLeast"/> level columns round it (OB50).</summary>
    public const string GoalStandsLow = "goalStandsLow";

    /// <summary>No house, schematic, tree, boulder, cloud, wall or room shell roofs the goal (OB51).</summary>
    public const string GoalUnderNoThing = "goalUnderNoThing";

    /// <summary>The kinds whose blocks over a goal make it a goal under a thing.</summary>
    public static readonly IReadOnlyList<string> Roofing =
        [ThingKinds.House, ThingKinds.Schematic, ThingKinds.Tree, ThingKinds.Boulder, ThingKinds.Cloud, ThingKinds.Wall,
         ThingKinds.Spawn, ThingKinds.WoolRoom];

    /// <summary>Every goal sight criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<string> All = [GoalNearOpenSky, GoalSeenAround, GoalFoundEarly, GoalStandsLow, GoalUnderNoThing];

    /// <summary>Every monument and core at fault, with its blocks and what was read.</summary>
    public static IReadOnlyList<PieceJudgement> Judge(VoxelWorld world, WorldProvenance record, MapIntent intent, WalkGround ground)
    {
        var expanded = SymmetryExpander.Expand(intent);
        var spawns = expanded.Spawns
            .Select(spawn => new NavPoint("spawn", spawn.Stamp.ToString(), spawn.Team,
                (int)Math.Floor(spawn.Point.X), (int)Math.Floor(spawn.Point.Z), (int)Math.Floor(spawn.Point.Y)))
            .ToList();
        var sky = GoalSight.UnderSky(ground, HeightDifference.Spans(record, blocks: 1));
        var faults = new List<PieceJudgement>();
        foreach (var (stamp, team, part, kind) in (expanded.Destroyables ?? []).Select(goal => (goal.Stamp, goal.Owner, ObjectiveStamper.BodyPart, "monument"))
                     .Concat((expanded.Cores ?? []).Select(goal => (goal.Stamp, goal.Owner, ObjectiveStamper.CasingPart, "core"))))
        {
            if (Extent.Box(record, new Subject(stamp, part)) is not { } box) continue;
            var read = GoalSight.Read(new GoalTarget(kind, stamp.ToString(), team, box), sky,
                (x, y, z) => BlockRoles.StopsSight(world.GetBlock(x, y, z).Id),
                (x, y, z) => BlockRoles.InTheWay(world.GetBlock(x, y, z).Id), spawns);
            if (read.Seat is null) continue;
            var blocks = box.Blocks().ToList();
            PieceJudgement Fault(string criterion, string says) => new(criterion, stamp.ToString(), null, blocks, says);

            if (read.SkyWalk is not { } walked || walked > GoalSight.SkyWalkMost)
                faults.Add(Fault(GoalNearOpenSky, read.SkyWalk is { } far
                    ? $"{far} blocks walked to open sky, wanted {GoalSight.SkyWalkMost} or less"
                    : "no open sky is walked to"));
            if (read.Around > 0 && read.SeenFrom < GoalSight.SeenFromLeast)
                faults.Add(Fault(GoalSeenAround, $"seen from {read.SeenFrom:P0} of the ground within {GoalSight.Reach} blocks walked, wanted {GoalSight.SeenFromLeast:P0} or more"));
            foreach (var journey in read.Journeys.Where(journey => journey.Attacks && journey.SeenAhead is not (<= GoalSight.SeenAheadBy)))
                faults.Add(Fault(GoalFoundEarly, journey.SeenAhead is { } late
                    ? $"{journey.Team} first sees it ahead {late:P0} of the way along its {journey.Length} block walk, wanted {GoalSight.SeenAheadBy:P0} or less"
                    : $"{journey.Team} never sees it ahead on its {journey.Length} block walk"));
            if (read.Rise is { } rise && rise.Rise >= GoalSight.RaisedFrom && rise.Platform < GoalSight.PlatformLeast)
                faults.Add(Fault(GoalStandsLow, $"{rise.Rise} blocks over the ground round it with {rise.Platform} level columns, wanted {GoalSight.PlatformLeast} or more"));
            if (read.Roof(sky) is { } roof && record.ClaimAt(roof.X, roof.Y, roof.Z)?.Owner is { } owner && Roofing.Contains(owner.Kind))
                faults.Add(Fault(GoalUnderNoThing, $"roofed at {roof.X},{roof.Y},{roof.Z} by {owner}"));
        }
        return faults;
    }
}
