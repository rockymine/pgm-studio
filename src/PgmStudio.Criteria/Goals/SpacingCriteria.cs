using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Intent;
using PgmStudio.World;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>One spacing row: from each thing of one kind, the walk to the nearest thing of another kind held to a limit.</summary>
/// <param name="Criterion">The criterion the row judges, holding one limit.</param>
/// <param name="Rule">The layout rule stating the limit.</param>
/// <param name="From">The kind walked from.</param>
/// <param name="To">The kind walked to.</param>
/// <param name="Opposing">Whether the walk ends at the other team's thing.</param>
public sealed record Spacing(Criterion Criterion, string Rule, string From, string To, bool Opposing)
{
    /// <summary>The range the walk is held to.</summary>
    public Limit Limit => Criterion.Limits[0];
}

/// <summary>The criteria that monuments, cores, wools and spawns stand the walking distances apart their rules state, over the built ground.</summary>
public static class SpacingCriteria
{
    private const string Goal = "goal";
    private const string Spawn = "spawn";
    private const string Wool = "wool";
    private const string Walked = "distance walked";

    /// <summary>The steepest climb over a stretch of a walk to a goal, in degrees from level.</summary>
    public const int SteepestClimb = 40;

    /// <summary>How near a laid path comes to a goal's blocks, in blocks across the plan.</summary>
    public const int PathReach = 6;

    /// <summary>The share of a team's land, from its front, where no goal of the team may stand.</summary>
    public const double FrontShare = 0.25;

    /// <summary>The walk from a goal to its own team's nearest spawn.</summary>
    public static readonly Spacing GoalNearOwnSpawn = new(Criterion.Complaint("goalNearOwnSpawn", CriteriaGroups.Goals,
        "A goal is walked to from its own team's nearest spawn within the limit.", Subject.Region(PlayRegions.Goal), Walked, new Limit("walk to own spawn", 40, 90, "blocks")),
        LayoutRules.ObjectiveSpawnDistance, Goal, Spawn, Opposing: false);

    /// <summary>The walk from a goal to its own team's nearest other goal.</summary>
    public static readonly Spacing OwnGoalsApart = new(Criterion.Complaint("ownGoalsApart", CriteriaGroups.Goals,
        "A goal is walked to from its own team's nearest other goal within the limit.", Subject.Region(PlayRegions.Goal), Walked, new Limit("walk to own goal", 35, 65, "blocks")),
        LayoutRules.OwnObjectiveSpacing, Goal, Goal, Opposing: false);

    /// <summary>The walk from a goal to the other team's nearest goal.</summary>
    public static readonly Spacing OpposingGoalsApart = new(Criterion.Complaint("opposingGoalsApart", CriteriaGroups.Goals,
        "A goal is walked to from the other team's nearest goal within the limit.", Subject.Region(PlayRegions.Goal), Walked, new Limit("walk to enemy goal", 85, 150, "blocks")),
        LayoutRules.OpposingObjectiveSpacing, Goal, Goal, Opposing: true);

    /// <summary>The walk from a wool to its own team's nearest other wool.</summary>
    public static readonly Spacing WoolsApart = new(Criterion.Complaint("woolsApart", CriteriaGroups.Goals,
        "A wool is walked to from its own team's nearest other wool within the limit.", Subject.Each(PieceKinds.WoolRoom), Walked, new Limit("walk to own wool", 50, 227, "blocks")),
        LayoutRules.WoolWoolDistance, Wool, Wool, Opposing: false);

    /// <summary>The walk from a wool to its own team's nearest spawn.</summary>
    public static readonly Spacing WoolFromSpawn = new(Criterion.Complaint("woolFromSpawn", CriteriaGroups.Goals,
        "A wool is walked to from its own team's nearest spawn within the limit.", Subject.Each(PieceKinds.WoolRoom), Walked, new Limit("walk to own spawn", 29, 176, "blocks")),
        LayoutRules.WoolSpawnDistance, Wool, Spawn, Opposing: false);

    /// <summary>Every spacing row.</summary>
    public static readonly IReadOnlyList<Spacing> Rows = [GoalNearOwnSpawn, OwnGoalsApart, OpposingGoalsApart, WoolsApart, WoolFromSpawn];

    /// <summary>The walk to the nearest enemy spawn over that to its own nearest spawn lies in its limit.</summary>
    public static readonly Criterion GoalSpawnRatio = Criterion.Complaint("goalSpawnRatio", CriteriaGroups.Goals,
        "The walk from a goal to the nearest enemy spawn over that to its own nearest spawn lies within the limit.", Subject.Region(PlayRegions.Goal), Walked,
        new Limit("enemy walk over own walk", 3, 4, "times"));

    /// <summary>Each team walks from a spawn to beside the goal, and its own team places no block.</summary>
    public static readonly Criterion GoalWalkedTo = Criterion.Complaint("goalWalkedTo", CriteriaGroups.Goals,
        "Every team walks from a spawn to beside a goal, and the goal's own team places no block on the way.", Subject.Region(PlayRegions.Goal), Walked);

    /// <summary>The careful walk from the goal's own team's nearest spawn climbs no stretch steeper than <see cref="SteepestClimb"/>.</summary>
    public static readonly Criterion GoalClimbedGently = Criterion.Complaint("goalClimbedGently", CriteriaGroups.Goals,
        "The careful walk from a goal's own team's nearest spawn climbs no stretch as steep as the limit.", Subject.Region(PlayRegions.Goal), Walked,
        Limit.Most(nameof(SteepestClimb), SteepestClimb - 1, "degrees"));

    /// <summary>A goal stands behind the front <see cref="FrontShare"/> of its own team's land, counted from the front toward the back.</summary>
    public static readonly Criterion GoalBehindFront = Criterion.Complaint("goalBehindFront", CriteriaGroups.Goals,
        "A goal stands behind the front share of its own team's land, counted from the front toward the back.", Subject.Region(PlayRegions.Goal), "extent void",
        Limit.Least(nameof(FrontShare), FrontShare, "share"));

    /// <summary>On a map that lays paths, a laid path's line comes within <see cref="PathReach"/> blocks of a column the goal owns.</summary>
    public static readonly Criterion GoalOnAPath = Criterion.Complaint("goalOnAPath", CriteriaGroups.Goals,
        "On a map that lays paths, a laid path comes within the limit of a column the goal owns.", Subject.Region(PlayRegions.Goal), null,
        Limit.Most(nameof(PathReach), PathReach, "blocks"));

    /// <summary>Every spacing criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All =
        [.. Rows.Select(row => row.Criterion), GoalSpawnRatio, GoalWalkedTo, GoalClimbedGently, GoalBehindFront, GoalOnAPath];

    private sealed record Spaced(PieceId Stamp, string Kind, string Team, WalkPlace Seat, IReadOnlyList<(int X, int Y, int Z)> Blocks);

    /// <summary>Every thing at fault, with its blocks and what was walked.</summary>
    internal static IReadOnlyList<Judgement> Judge(Space space)
    {
        if (space is not { World: { } world, Ground: { } ground, Record: var record, Standing: { } standing }) return [];
        var things = Things(space, standing, ground);
        var faults = new List<Judgement>(Behind(world, record, space.Zones.Floor, things));
        var paths = record.PiecesLaying(StampParts.Paving).SelectMany(path => path.Shape!.Centreline()).ToHashSet();
        if (paths.Count > 0)
            foreach (var goal in things.Where(thing => thing.Kind == Goal))
            {
                var owned = record.BlocksOf(goal.Stamp).Keys.ToList();
                var (minX, maxX) = (owned.Min(cell => cell.X), owned.Max(cell => cell.X));
                var (minZ, maxZ) = (owned.Min(cell => cell.Z), owned.Max(cell => cell.Z));
                var nearest = paths.Min(cell => Math.Max(Math.Max(minX - cell.X, cell.X - maxX), Math.Max(minZ - cell.Z, cell.Z - maxZ)));
                if (nearest > PathReach)
                    faults.Add(Fault(goal, GoalOnAPath, $"the nearest laid path is {nearest} blocks off, wanted {PathReach} or less"));
            }
        foreach (var from in things.Where(thing => thing.Kind is Goal or Wool))
        {
            var field = Walk.Field(from.Seat, ground, WalkAim.Reach);
            foreach (var row in Rows.Where(row => row.From == from.Kind))
                if (Nearest(field, things, from, row.To, row.Opposing) is var (to, cost) && row.Limit.Outside(cost.Distance) > 0)
                    faults.Add(Fault(from, row.Criterion, $"{cost.Distance} blocks walked to {to.Stamp}, wanted {row.Limit.Words} ({row.Rule})"));
            if (from.Kind != Goal) continue;
            foreach (var team in things.Where(thing => thing.Kind == Spawn).Select(thing => thing.Team).Distinct(StringComparer.OrdinalIgnoreCase))
                if (!things.Any(thing => thing.Kind == Spawn && Same(thing.Team, team) && field.ContainsKey(thing.Seat)))
                    faults.Add(Fault(from, GoalWalkedTo, $"no spawn of {team} walks to it, even placing blocks"));
            if (Nearest(field, things, from, Spawn, opposing: false) is not var (_, home)) continue;
            if (Nearest(field, things, from, Spawn, opposing: false) is var (homeSpawn, _)
                && Walk.Between(homeSpawn.Seat, from.Seat, ground, WalkAim.Careful) is { } careful
                && WalkGrade.Steepest(careful.Places, ground.BlocksPerCell) is { Degrees: >= SteepestClimb } climb)
                faults.Add(Fault(from, GoalClimbedGently, $"the careful walk from its team's nearest spawn climbs {climb.Degrees} degrees "
                    + $"from {climb.From.X},{climb.From.Y},{climb.From.Z} to {climb.To.X},{climb.To.Y},{climb.To.Z}, wanted under {SteepestClimb}"));
            if (home.Blocks > 0)
                faults.Add(Fault(from, GoalWalkedTo, $"{home.Blocks} blocks placed on the walk from its team's nearest spawn"));
            if (Nearest(field, things, from, Spawn, opposing: true) is var (_, away) && home.Distance > 0
                && GoalSpawnRatio.Limits[0].Outside((double)away.Distance / home.Distance) > 0)
                faults.Add(Fault(from, GoalSpawnRatio, $"{(double)away.Distance / home.Distance:0.0} times as far from the nearest enemy spawn "
                    + $"({away.Distance}) as from its own ({home.Distance}), wanted {GoalSpawnRatio.Limits[0].Words} ({LayoutRules.ObjectiveSpawnRatio})"));
        }
        return faults;
    }

    private static IEnumerable<Judgement> Behind(VoxelWorld world, WorldProvenance record, int floor, IReadOnlyList<Spaced> things)
    {
        var teams = things.Where(thing => thing.Kind == Spawn).GroupBy(thing => thing.Team.ToLowerInvariant())
            .Select(team => (Team: team.Key, X: team.Average(spawn => Centre(spawn.Seat.X, spawn.Seat.Z)[0]),
                Z: team.Average(spawn => Centre(spawn.Seat.X, spawn.Seat.Z)[1]))).ToList();
        if (teams.Count != 2) yield break;
        var land = Extent.Land(world, record, new HashSet<(int X, int Z)>(), floor);
        var (middleX, middleZ) = ((teams[0].X + teams[1].X) / 2, (teams[0].Z + teams[1].Z) / 2);
        foreach (var (team, spawnX, spawnZ) in teams)
        {
            var length = Math.Sqrt(Math.Pow(spawnX - middleX, 2) + Math.Pow(spawnZ - middleZ, 2));
            if (length == 0) continue;
            double Depth(double x, double z) => ((x - middleX) * (spawnX - middleX) + (z - middleZ) * (spawnZ - middleZ)) / length;
            var spawnCell = Column.Holding(spawnX, spawnZ);
            double DepthOf(Column cell) => Depth(cell.Centre[0], cell.Centre[1]);
            var pieces = land.Components();
            var shared = Columns.Empty;
            var island = new List<Column>();
            foreach (var piece in pieces)
            {
                var own = piece.Where(cell => DepthOf(cell) >= 0).ToList();
                if (own.Count == piece.Count || piece.Contains(spawnCell)) island.AddRange(own);
                else if (own.Count > 0) shared = shared.Union(piece);
            }
            if (island.Count == 0) continue;
            var depths = island.Select(DepthOf).ToList();
            var (front, back) = (depths.Min(), depths.Max());
            if (back <= front) continue;
            foreach (var goal in things.Where(thing => thing.Kind == Goal && Same(thing.Team, team)))
            {
                var (goalX, goalZ) = (goal.Blocks.Average(block => Centre(block.X, block.Z)[0]), goal.Blocks.Average(block => Centre(block.X, block.Z)[1]));
                var share = (Depth(goalX, goalZ) - front) / (back - front);
                if (shared.Contains(Column.Holding(goalX, goalZ)))
                    yield return Fault(goal, GoalBehindFront, "on land both teams stand on, between the teams");
                else if (share < FrontShare)
                    yield return Fault(goal, GoalBehindFront, share < 0
                        ? $"{-share * (back - front):0} blocks in front of its team's land, between the teams"
                        : $"{share * (back - front):0} blocks back from its front, {share:P0} of its team's land of {back - front:0} blocks, wanted {FrontShare:P0} or more");
            }
        }
    }

    private static List<Spaced> Things(Space space, Standing standing, WalkGround ground)
    {
        var (record, expanded) = (space.Record, space.Stated);
        var things = new List<Spaced>();
        foreach (var (stamp, team, part) in (expanded.Destroyables ?? []).Select(goal => (goal.Stamp, goal.Owner, StampParts.Body))
                     .Concat((expanded.Cores ?? []).Select(goal => (goal.Stamp, goal.Owner, StampParts.Casing))))
            if (Extent.Box(record, new Subject(stamp, part)) is { } box && Walk.SeatBy(box, ground) is { } seat)
                things.Add(new Spaced(stamp, Goal, team, seat, [.. box.Blocks()]));
        foreach (var spawn in expanded.Spawns)
            if (space.SeatAt(standing.PointOf(spawn)) is { } seat) things.Add(new Spaced(spawn.Stamp, Spawn, spawn.Team, seat, [(seat.X, seat.Y, seat.Z)]));
        foreach (var wool in expanded.Wools ?? [])
            if (space.SeatAt(standing.PointOf(wool)) is { } seat) things.Add(new Spaced(wool.Stamp, Wool, wool.Owner, seat, [(seat.X, seat.Y, seat.Z)]));
        return things;
    }

    private static double[] Centre(int x, int z) => new Column(x, z).Centre;

    private static (Spaced Thing, WalkCost Cost)? Nearest(Dictionary<WalkPlace, WalkCost> field, IReadOnlyList<Spaced> things,
        Spaced from, string kind, bool opposing) =>
        things.Where(thing => thing.Kind == kind && thing.Stamp != from.Stamp && Same(thing.Team, from.Team) != opposing
                              && field.ContainsKey(thing.Seat))
            .Select(thing => (thing, field[thing.Seat])).OrderBy(pair => pair.Item2.Distance)
            .Cast<(Spaced, WalkCost)?>().FirstOrDefault();

    private static Judgement Fault(Spaced thing, Criterion criterion, string says) => criterion.Fails(thing.Stamp, thing.Blocks, says);

    private static bool Same(string left, string right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}
