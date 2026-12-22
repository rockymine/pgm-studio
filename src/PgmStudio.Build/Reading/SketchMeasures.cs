using PgmStudio.Minecraft.Movement;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Build.Composition.Derive;
using PgmStudio.Build.Composition.Evaluate;
using PgmStudio.Build.Composition.Evaluate.Terms;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Reading;

/// <summary>Every layout term asked of a drawn map, each a complaint or a report where its value leaves its band.</summary>
public static class SketchMeasures
{
    /// <summary>The cell the sketch's ground is read at, in blocks: one, so every count, width and walk is taken
    /// on the blocks the map is built of and the bands are stated in blocks.</summary>
    public const int MeasureCell = 1;

    /// <summary>How far a marker may stand from the ground its walk runs over and still be seated on the nearest
    /// of it, in blocks.</summary>
    public const int MarkerSnapBlocks = 10;

    /// <summary>The terms asked: those reading the board's structure, and those walking a team's own ground or the
    /// fanned closure between its markers, and nothing of a plan. The floors are here as well as the bands they
    /// share a measure with, so a composed board can be gated on its sketch; <see cref="Check"/> asks only those
    /// <see cref="EvaluationProfile.Default"/> holds an authored board to.</summary>
    public static readonly IReadOnlyList<ILayoutTerm> Terms =
    [
        new SpawnWoolFloor(), new SpawnFrontFloor(), new WoolFrontFloor(), new FrontlineCount(), new FrontlineWidth(), new BandCount(), new NeutralSteppingCount(), new TeamSteppingCount(),
        new IsolationCutCount(), new EnclosedVoidCount(), new LaneWidth(), new LaneLength(),
        new WoolWoolDistance(), new SpawnWoolDistance(), new SpawnWoolSpread(), new WoolFrontDistance(),
        new WoolFrontBalance(), new SpawnWoolRatio(), new WoolFrontRatio(), new WoolFrontRemoteness(),
        new GoalSpawnRatio(), new OwnGoalDistance(), new OpposingGoalDistance(), new GoalSpawnDistance(),
        new ThinMiddle(), new LongMiddle(), new DeadShare(), new RouteInterference(),
    ];

    /// <summary>The complaints where the board built from layout and intent measures outside its bands or floors.</summary>
    public static Findings Check(string layoutJson, MapIntent intent)
    {
        if (Context(layoutJson, intent) is not { } context) return Findings.None;
        return new Findings([
            .. Terms.Where(term => EvaluationProfile.Default.Enabled(term.Id))
                .Select(term => term.Measure(context).Violation).OfType<Violation>()
                .Select(violation => violation.Finding.AsComplaint()),
        ]);
    }

    /// <summary>The context the terms read the sketch's board in: its structure block by block, the team's
    /// own ground and the build cells with the authored spawns and wools seated on them, and on a two-team board
    /// the fanned closure with each goal and the other team's copy of it. Null where the layout builds nothing.</summary>
    public static EvalContext? Context(
        string layoutJson, MapIntent intent, int cell = MeasureCell)
    {
        if (SketchGround.Of(layoutJson, intent, cell) is not { } ground) return null;
        BoardStructure structure;
        try { structure = BoardDeriver.Derive(ground); }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or KeyNotFoundException)
        { return null; }

        var spawns = intent.Spawns.Where(spawn => Authored(spawn.Stamp)).ToList();
        var wools = (intent.Wools ?? []).Where(wool => Authored(wool.Stamp)).ToList();
        var goals = (intent.Destroyables ?? []).Where(goal => Authored(goal.Stamp)).Select(goal => (goal.Id, Kind: "destroyable", goal.Stamp, goal.Anchor))
            .Concat((intent.Cores ?? []).Where(core => Authored(core.Stamp)).Select(core => (core.Id, Kind: "core", core.Stamp, core.Anchor)))
            .ToList();
        var teams = Math.Max(1, IntentCheck.Teams(intent));

        var own = ground.UnitFilled.Concat(AuthoredBuild(intent, ground)).ToHashSet();
        var ownGround = WalkGround.Over(own, ground.Cell);
        (int, int)? Seat(Pt point, IReadOnlySet<(int, int)> walkable) =>
            ((Column)Coarse(point, ground.Cell)).NearestWithin(CellFlow.CellsFor(MarkerSnapBlocks, ground.Cell), near => walkable.Contains(near));
        var walks = new BoardWalks(ownGround,
            [.. spawns.Select(spawn => new BoardMarker(spawn.Id, spawn.Id, Seat(spawn.Point, own)))],
            [.. wools.Select(wool => new BoardMarker(wool.Id, wool.Id, Seat(wool.Spawn, own)))]);

        GoalDistances.GoalGround? goalGround = null;
        if (teams == 2 && goals.Count > 0 && spawns.Count > 0)
        {
            var closure = ground.Filled.Keys.Concat(ground.Build).ToHashSet();
            var images = (intent.Destroyables ?? []).Select(goal => (goal.Stamp, goal.Anchor))
                .Concat((intent.Cores ?? []).Select(core => (core.Stamp, core.Anchor)))
                .Where(goal => goal.Stamp.Image == 1)
                .ToDictionary(goal => goal.Stamp.Identity, goal => goal.Anchor);
            var seats = goals.Select(goal => new GoalDistances.GoalSeat(goal.Id, goal.Kind, goal.Id, Seat(goal.Anchor, closure),
                images.TryGetValue(goal.Stamp.Identity, out var image) ? Seat(image, closure) : null)).ToList();
            var enemy = intent.Spawns.Where(spawn => spawn.Stamp.Image == 1).Select(spawn => Seat(spawn.Point, closure));
            goalGround = new GoalDistances.GoalGround(WalkGround.Over(closure, ground.Cell), seats,
                [.. spawns.Select(spawn => Seat(spawn.Point, closure)).OfType<(int, int)>()],
                [.. enemy.OfType<(int, int)>()]);
        }

        var pois = new List<CellPoi>();
        void Poi(string id, string kind, PieceId stamp, Pt point)
        {
            var (x, z) = Coarse(point, ground.Cell);
            pois.Add(new CellPoi(string.IsNullOrEmpty(stamp.Unit) ? id : stamp.Unit, kind, stamp.Image, x, z));
        }
        foreach (var spawn in intent.Spawns) Poi(spawn.Id, "spawn", spawn.Stamp, spawn.Point);
        foreach (var wool in intent.Wools ?? []) Poi(wool.Id, "wool", wool.Stamp, wool.Spawn);
        foreach (var goal in intent.Destroyables ?? []) Poi(goal.Id, "destroyable", goal.Stamp, goal.Anchor);
        foreach (var core in intent.Cores ?? []) Poi(core.Id, "core", core.Stamp, core.Anchor);

        return EvalContext.OfBoard(structure, CellNav.Of(ground, pois), walks, goalGround, teams, (intent.Symmetry ?? Fold.None).Mode,
            new BoardGoals(wools.Count, goals.Count(goal => goal.Kind == "destroyable"), goals.Count(goal => goal.Kind == "core")),
            intent.MaxPlayers, () => SketchPlayCheck.Check(layoutJson, intent));
    }

    private static IEnumerable<(int, int)> AuthoredBuild(MapIntent intent, BoardGround ground)
    {
        var authored = SketchGround.AuthoredAreas(intent).SelectMany(area => area.Cells()).ToHashSet();
        return ground.Build.Where(cell => authored.Contains(((int)Math.Floor((cell.Item1 + 0.5) * ground.Cell), (int)Math.Floor((cell.Item2 + 0.5) * ground.Cell))));
    }

    private static bool Authored(PieceId stamp) => string.IsNullOrEmpty(stamp.Kind) || stamp.Image == 0;

    private static (int, int) Coarse(Pt point, int cell) =>
        ((int)Math.Floor(point.X / cell), (int)Math.Floor(point.Z / cell));
}
