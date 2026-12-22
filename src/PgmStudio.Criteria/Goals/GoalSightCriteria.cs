using PgmStudio.Analysis.Playability;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>How a monument or core is found: open sky near it, ground and attackers that see it, level ground round it, no thing over it.</summary>
public static class GoalSightCriteria
{
    /// <summary>A player walks from the goal to open sky within <see cref="SkyWalkMost"/> blocks (OB40).</summary>
    public static readonly Criterion GoalNearOpenSky = Criterion.Complaint("goalNearOpenSky", CriteriaGroups.Goals,
        "A player walks from the goal to open sky within the limit.", Subject.Region(PlayRegions.Goal), "cover up", Limit.Most(nameof(SkyWalkMost), SkyWalkMost, "blocks")) with { Alias = ObjectiveRules.GoalBuried };

    /// <summary>At least <see cref="SeenFromLeast"/> of the ground within its reach sees the goal (OB41).</summary>
    public static readonly Criterion GoalSeenAround = Criterion.Complaint("goalSeenAround", CriteriaGroups.Goals,
        "At least the limit share of the ground within reach of the goal sees it.", Subject.Region(PlayRegions.Goal), "sight line", Limit.Least(nameof(SeenFromLeast), SeenFromLeast, "share"), Limit.Most(nameof(GoalSight.Reach), GoalSight.Reach, "blocks")) with { Alias = ObjectiveRules.GoalHidden };

    /// <summary>Every attacking team sees the goal ahead within <see cref="SeenAheadBy"/> of its walk (OB42).</summary>
    public static readonly Criterion GoalFoundEarly = Criterion.Complaint("goalFoundEarly", CriteriaGroups.Goals,
        "Every attacking team sees the goal ahead within the limit share of its walk.", Subject.Region(PlayRegions.Goal), "sight line", Limit.Most(nameof(SeenAheadBy), SeenAheadBy, "share")) with { Alias = ObjectiveRules.GoalFoundLate };

    /// <summary>A goal raised <see cref="RaisedFrom"/> blocks or more has <see cref="PlatformLeast"/> level columns round it (OB50).</summary>
    public static readonly Criterion GoalStandsLow = Criterion.Complaint("goalStandsLow", CriteriaGroups.Goals,
        "A goal raised the limit or more over the ground has as many level columns round it as the platform limit.", Subject.Region(PlayRegions.Goal), "heightDifference local", Limit.Most(nameof(RaisedFrom), RaisedFrom - 1, "blocks"), Limit.Least(nameof(PlatformLeast), PlatformLeast, "columns")) with { Alias = ObjectiveRules.GoalRaised };

    /// <summary>No house, schematic, tree, boulder, cloud, wall or room shell roofs the goal (OB51).</summary>
    public static readonly Criterion GoalUnderNoThing = Criterion.Complaint("goalUnderNoThing", CriteriaGroups.Goals,
        "No house, schematic, tree, boulder, cloud, wall or room shell roofs the goal.", Subject.Region(PlayRegions.Goal), "cover up") with { Alias = ObjectiveRules.GoalUnderAThing };

    /// <summary>The longest walk from a goal to open sky, in blocks.</summary>
    public const int SkyWalkMost = 20;

    /// <summary>The least share of the ground around a goal that sees it.</summary>
    public const double SeenFromLeast = 0.15;

    /// <summary>The latest share of an attacking walk by which the goal is first seen ahead.</summary>
    public const double SeenAheadBy = 0.6;

    /// <summary>The least rise over the ground round a goal at which its level ground is counted.</summary>
    public const int RaisedFrom = 8;

    /// <summary>The fewest columns of ground level with a raised goal's seat.</summary>
    public const int PlatformLeast = 40;

    /// <summary>The kinds whose blocks over a goal make it a goal under a thing.</summary>
    public static readonly IReadOnlyList<string> Roofing =
        [PieceKinds.House, PieceKinds.Schematic, PieceKinds.Tree, PieceKinds.Boulder, PieceKinds.Cloud, PieceKinds.Wall,
         PieceKinds.Spawn, PieceKinds.WoolRoom];

    /// <summary>Every goal sight criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [GoalNearOpenSky, GoalSeenAround, GoalFoundEarly, GoalStandsLow, GoalUnderNoThing];

    /// <summary>Every monument and core at fault, with its blocks and what was read.</summary>
    internal static IReadOnlyList<Judgement> Judge(Space space)
    {
        if (space is not { World: { } world, Ground: { } ground, Record: var record, Stated: var expanded, Standing: { } standing }) return [];
        var spawns = expanded.Spawns
            .Select(spawn => (spawn, Block: Space.BlockHolding(standing.PointOf(spawn))))
            .Select(held => new NavPoint("spawn", held.spawn.Stamp.ToString(), held.spawn.Team, held.Block.X, held.Block.Z, held.Block.Y))
            .ToList();
        var sky = GoalSight.UnderSky(ground, HeightDifference.Spans(record, blocks: 1));
        var faults = new List<Judgement>();
        foreach (var (stamp, team, part, kind) in (expanded.Destroyables ?? []).Select(goal => (goal.Stamp, goal.Owner, StampParts.Body, "monument"))
                     .Concat((expanded.Cores ?? []).Select(goal => (goal.Stamp, goal.Owner, StampParts.Casing, "core"))))
        {
            if (Extent.Box(record, new Subject(stamp, part)) is not { } box) continue;
            var read = GoalSight.Read(new GoalTarget(kind, stamp.ToString(), team, box), sky,
                (x, y, z) => Blocks.Is(world.GetBlock(x, y, z).Id, BlockTag.StopsSight),
                (x, y, z) => Blocks.InTheWay(world.GetBlock(x, y, z).Id), spawns);
            if (read.Seat is null) continue;
            var blocks = box.Blocks().ToList();

            faults.AddRange(Faults(read, sky, stamp, blocks));
            if (read.Roof(sky) is { } roof && record.BlockAt(roof.X, roof.Y, roof.Z)?.Piece is { } owner && Roofing.Contains(owner.Kind))
                faults.Add(GoalUnderNoThing.Fails(stamp, blocks, $"roofed at {roof.X},{roof.Y},{roof.Z} by {owner}"));
        }
        return faults;
    }

    /// <summary>The faults one goal's read shows, each naming the step that laid most of what roofs or hides it.</summary>
    /// <param name="skyAsked">Whether the walk to open sky is judged.</param>
    /// <param name="causeAt">The build step that laid a block, or null.</param>
    public static IEnumerable<Judgement> Faults(GoalRead read, WalkGround sky, Subject subject, IReadOnlyList<(int X, int Y, int Z)> blocks,
        bool skyAsked = true, Func<int, int, int, string?>? causeAt = null)
    {
        if (read.Seat is not { } seat) yield break;
        string? By(IEnumerable<(int X, int Y, int Z)> laid) => causeAt is null ? null : GoalSight.MostlyBy(causeAt, laid)?.Step;

        if (skyAsked && (read.SkyWalk is not { } walked || walked > SkyWalkMost))
            yield return GoalNearOpenSky.Fails(subject, blocks, read.SkyWalk is { } far
                ? $"{far} blocks walked to open sky, wanted {SkyWalkMost} or less"
                : "no open sky is walked to", By(read.Roof(sky) is { } roof ? [roof] : []));
        if (read.Around > 0 && read.SeenFrom < SeenFromLeast)
            yield return GoalSeenAround.Fails(subject, blocks,
                $"seen from {read.SeenFrom:P0} of the ground within {GoalSight.Reach} blocks walked, wanted {SeenFromLeast:P0} or more", By(read.Hiders));
        foreach (var journey in read.Journeys.Where(journey => journey.Attacks && journey.SeenAhead is not (<= SeenAheadBy)))
            yield return GoalFoundEarly.Fails(subject, blocks, journey.SeenAhead is { } late
                ? $"{journey.Team} first sees it ahead {late:P0} of the way along its {journey.Length} block walk, wanted {SeenAheadBy:P0} or less"
                : $"{journey.Team} never sees it ahead on its {journey.Length} block walk", By(journey.Hiders));
        if (read.Rise is { } rise && rise.Rise >= RaisedFrom && rise.Platform < PlatformLeast)
            yield return GoalStandsLow.Fails(subject, blocks,
                $"{rise.Rise} blocks over the ground round it with {rise.Platform} level columns, wanted {PlatformLeast} or more",
                By([(seat.X, seat.Y - 1, seat.Z)]));
    }
}
