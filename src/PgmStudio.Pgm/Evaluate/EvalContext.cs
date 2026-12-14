using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Pgm.Derive;
using PgmStudio.Pgm.Evaluate.Terms;
using PgmStudio.Pgm.Boards;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Evaluate;

/// <summary>
/// The derived-once context every term reads: the plan, its <see cref="ContactGraph"/> (the rect-layer
/// adjacency), the structural <see cref="Finding"/>s (parse/overlap/reachability), the raster-layer
/// <see cref="BoardStructure"/> (islands, zone kinds, holes, lanes), and the authored metric bands. A term
/// never re-derives any of these — it reads them here. <see cref="Board"/> is computed lazily, so a hard-only
/// gate (which needs the board for no term) never pays for the raster derive on its resample loop.
/// </summary>
public sealed class EvalContext
{
    private readonly BoardModel? _plan;
    private readonly ContactGraph? _contacts;
    private readonly Lazy<Findings> _findings;

    /// <summary>The plan the board was read off. A context read off another ground has none, and a term that
    /// asks for one is not a term that ground answers.</summary>
    public BoardModel Plan => _plan ?? throw NoPlan();
    public ContactGraph Contacts => _contacts ?? throw NoPlan();

    /// <summary>Whether a plan stands behind the board.</summary>
    public bool HasPlan => _plan is not null;

    /// <summary>What the board's own checks found: the plan validator's findings for a plan, and for a board
    /// read off a sketch the sketch's play check. A term whose measure a check already takes reads its finding
    /// here.</summary>
    public Findings Findings => _findings.Value;
    public SeedEnvelopes Envelopes { get; }

    /// <summary>How many images the board's symmetry has, which is how many teams share it.</summary>
    public int Order { get; }

    /// <summary>What the board is played for.</summary>
    public BoardGoals Goals { get; }

    /// <summary>How many players the board is laid out for, which sizes its middle.</summary>
    public int MaxPlayers { get; }

    private readonly Lazy<MidBand?> _mid;

    /// <summary>The build band between the fronts, measured across them and front to front; null where the board
    /// has none.</summary>
    internal MidBand? Mid => _mid.Value;

    private readonly Lazy<BoardStructure> _board;
    public BoardStructure Board => _board.Value;

    private readonly Lazy<PlanFlow.Result> _flow;
    private readonly Lazy<BoardWalks> _walks;
    private readonly Lazy<GoalDistances.GoalGround?> _goalGround;

    /// <summary>The team's own ground and the markers its distance terms walk between.</summary>
    public BoardWalks Walks => _walks.Value;

    /// <summary>The fanned closure a destroy goal's walks are taken over, or null where the board answers none.</summary>
    public GoalDistances.GoalGround? GoalGround => _goalGround.Value;

    /// <summary>What the board asks of the two sides: each demand set's walk, its decisions, and the ground no
    /// journey reaches. Lazy for the same reason <see cref="Board"/> is — a hard-only gate never pays for a
    /// traversal it does not read.</summary>
    public PlanFlow.Result Flow => _flow.Value;

    private EvalContext(
        BoardModel? plan, ContactGraph? contacts, Lazy<Findings> findings, SeedEnvelopes envelopes, int order, BoardGoals goals,
        int maxPlayers, Lazy<BoardStructure> board, Lazy<BoardWalks> walks, Lazy<GoalDistances.GoalGround?> goalGround,
        Func<BoardStructure, MidBand?> mid, Func<PlanFlow.Result> flow)
    {
        _flow = new Lazy<PlanFlow.Result>(flow);
        MaxPlayers = maxPlayers;
        _mid = new Lazy<MidBand?>(() => mid(board.Value));
        _walks = walks;
        _goalGround = goalGround;
        _plan = plan;
        _contacts = contacts;
        _findings = findings;
        Envelopes = envelopes;
        Order = order;
        Goals = goals;
        _board = board;
    }

    /// <summary>Build the context for a plan, deriving the contact graph and running the structural validator
    /// once. Pass the authored <paramref name="envelopes"/> for soft scoring; omit for a hard-only gate.</summary>
    public static EvalContext Build(BoardModel plan, SeedEnvelopes? envelopes = null)
    {
        var contacts = ContactGraph.Build(plan);
        var findings = BoardValidator.Check(plan);
        var placed = plan.Placements;
        return new EvalContext(plan, contacts, new Lazy<Findings>(findings), envelopes ?? SeedEnvelopes.Empty,
            Symmetry.Order(plan.Globals.Symmetry),
            new BoardGoals(placed.Wools.Count, placed.Destroyables.Count, placed.Cores.Count), plan.Globals.MaxPlayers,
            new Lazy<BoardStructure>(() => BoardDeriver.Derive(plan)),
            new Lazy<BoardWalks>(() => BoardWalks.Of(plan)),
            new Lazy<GoalDistances.GoalGround?>(() => GoalDistances.Ground(plan)),
            _ => MidBand.Read(plan), () => PlanFlow.Read(plan));
    }

    /// <summary>The context for a board read off a ground with no plan behind it: the terms that read only the
    /// board's structure answer it, those taking a check's measure read <paramref name="findings"/>, and one that
    /// asks for the plan is refused.</summary>
    public static EvalContext OfBoard(
        BoardStructure board, PlanNav nav, BoardWalks walks, GoalDistances.GoalGround? goalGround, int order,
        string? mode, BoardGoals goals, int maxPlayers, SeedEnvelopes envelopes, Func<Findings> findings) =>
        new(null, null, new Lazy<Findings>(findings), envelopes, order, goals, maxPlayers, new Lazy<BoardStructure>(() => board),
            new Lazy<BoardWalks>(() => walks), new Lazy<GoalDistances.GoalGround?>(() => goalGround),
            structure => MidBand.Of(structure, mode), () => PlanFlow.Read(nav, () => board));

    private static InvalidOperationException NoPlan() =>
        new("this board was read off a ground with no plan behind it");
}

/// <summary>What a board is played for: how many wools, destroyables and cores it carries.</summary>
public readonly record struct BoardGoals(int Wools, int Destroyables, int Cores);

/// <summary>One rule, one term: reads derived measurables only (never a shape/family name — the enumeration
/// trap), cites exactly one <see cref="RuleId"/> from <see cref="LayoutRules"/>, and is pure (no RNG, no IO).</summary>
public interface ILayoutTerm
{
    /// <summary>Stable term id (e.g. <c>band-wool-clearance</c>) — the profile's enable/weight key.</summary>
    string Id { get; }

    /// <summary>The single layout rule this term scores (e.g. <see cref="LayoutRules.MidZoneNearWool"/>).</summary>
    string RuleId { get; }

    TermKind Kind { get; }

    /// <summary>Score this term against the derived context: a distance (0 inside band; always 0 for hard) and,
    /// when the term fires, a <see cref="Violation"/>.</summary>
    TermScore Measure(EvalContext ctx);
}
