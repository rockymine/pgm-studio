using PgmStudio.Criteria;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Geom;
using PgmStudio.Build.Composition.Derive;
using PgmStudio.Build.Composition.Boards;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Composition.Evaluate.Terms;

/// <summary>The walk from a team's spawn to the wool nearest it.</summary>
public sealed class SpawnWoolDistance : ClosestWalk
{
    public override string Id => "spawn-wool-distance";
    public override string RuleId => LayoutRules.WoolSpawnDistance;
    public override Limit Limit => SpacingCriteria.WoolFromSpawn.Limits[0];

    protected override (double? Blocks, (int, int)? A, (int, int)? B, string First, string Second) Pair(EvalContext ctx) => Closest(ctx);

    protected override string Reads(EvalContext ctx, string value)
    {
        var closest = Closest(ctx);
        return $"wool '{closest.Wool}' has a walking distance of {value} from spawn '{closest.Spawn}'";
    }

    protected override IReadOnlyList<string> Subjects(EvalContext ctx) =>
        ctx.Walks.Spawns.Select(s => s.Owner).Concat(ctx.Walks.Wools.Select(w => w.Owner)).Distinct().ToList();

    internal static (double? Blocks, (int, int)? A, (int, int)? B, string Spawn, string Wool) Closest(EvalContext ctx)
    {
        var ground = ctx.Walks.Ground;
        var spawns = ctx.Walks.Spawns.Where(s => s.Cell is not null).Select(s => (s.Id, Cell: s.Cell!.Value)).ToList();
        var wools = ctx.Walks.Wools.Where(w => w.Cell is not null).Select(w => (w.Id, Cell: w.Cell!.Value)).ToList();
        if (spawns.Count == 0 || wools.Count == 0) return (null, null, null, "", "");

        double? best = null;
        (int, int)? ba = null, bb = null;
        string spawnId = "", woolId = "";
        foreach (var s in spawns)
            foreach (var w in wools)
                if (ground.Stand(s.Cell) is { } from && ground.Stand(w.Cell) is { } to
                    && Walk.Between(from, to, ground) is { } walked
                    && walked.Cost.Distance < (best ?? double.MaxValue))
                    { best = walked.Cost.Distance; ba = s.Cell; bb = w.Cell; spawnId = s.Id; woolId = w.Id; }
        return (best, ba, bb, spawnId, woolId);
    }
}

/// <summary>WL2 as a hard floor: the spawn and its nearest wool must be at least <see cref="MinBlocks"/> blocks
/// apart <b>by the walk</b> (the same measure as <see cref="SpawnWoolDistance"/>, not
/// straight-line). The generator clears it comfortably — the authored floor is ~30 by traversal — so it costs
/// nothing today; the surface measure is the correct one to guard against a generator cramming a wool onto
/// spawn, which a Euclidean gate would let through wherever the walk round is long.</summary>
public sealed class SpawnWoolFloor : ILayoutTerm
{
    /// <summary>WL2's 20 blocks, now read as real travel rather than straight-line.</summary>
    public const int MinBlocks = 20;

    public string Id => "spawn-wool-floor";
    public string RuleId => LayoutRules.WoolSpawnFloor;
    public TermKind Kind => TermKind.Hard;

    public TermScore Measure(EvalContext ctx)
    {
        var (blocks, a, b, _, _) = SpawnWoolDistance.Closest(ctx);
        if (blocks is null || blocks.Value >= MinBlocks) return TermScores.Clean(this);

        var evidence = SurfaceNav.RouteEvidence(ctx.Walks.Ground, a, b, blocks.Value, MinBlocks);
        var subjects = ctx.Walks.Spawns.Select(s => s.Owner).Concat(ctx.Walks.Wools.Select(w => w.Owner)).Distinct().ToList();
        return TermScores.Violated(this, $"the walking distance from a spawn to its nearest wool is {blocks:0} blocks, less than {MinBlocks} blocks", subjects, evidence,
            new Measurement(blocks.Value, Low: MinBlocks));
    }
}

/// <summary>WL2's lane clause as a hard term: a wool room may not share an edge with the room of its own team's
/// spawn. A corner touch shares no edge, and a room a gap away from its spawn is the distance terms' to judge.
/// Reads the rooms as the sketch's board check measures them.</summary>
public sealed class WoolRoomSpawnSeam : ILayoutTerm
{
    public string Id => "wool-room-spawn-seam";
    public string RuleId => LayoutRules.WoolRoomTouchesSpawn;
    public TermKind Kind => TermKind.Hard;

    public TermScore Measure(EvalContext ctx) => TermScores.Raised(this, ctx);
}
