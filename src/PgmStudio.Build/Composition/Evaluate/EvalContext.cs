using PgmStudio.Geom;
using PgmStudio.Build.Composition.Derive;
using PgmStudio.Build.Composition.Evaluate.Terms;
using PgmStudio.Build.Composition.Boards;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Composition.Evaluate;

/// <summary>What every term reads of a board, each part worked out once and only when a term reads it: findings, structure, walks and flow.</summary>
public sealed class EvalContext
{
    private readonly Lazy<Findings> _findings;

    /// <summary>What the board's own checks found, the sketch's play check. A term whose measure a check already
    /// takes reads its finding here.</summary>
    public Findings Findings => _findings.Value;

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

    private readonly Lazy<CellFlow.Result> _flow;
    private readonly Lazy<BoardWalks> _walks;
    private readonly Lazy<GoalDistances.GoalGround?> _goalGround;

    /// <summary>The team's own ground and the markers its distance terms walk between.</summary>
    public BoardWalks Walks => _walks.Value;

    /// <summary>The fanned closure a destroy goal's walks are taken over, or null where the board answers none.</summary>
    public GoalDistances.GoalGround? GoalGround => _goalGround.Value;

    /// <summary>What the board asks of the two sides: each demand set's walk, its decisions, and the ground no
    /// journey reaches. Lazy for the same reason <see cref="Board"/> is — a hard-only gate never pays for a
    /// traversal it does not read.</summary>
    public CellFlow.Result Flow => _flow.Value;

    /// <summary>The board's cells the flow is read over.</summary>
    public CellNav Nav { get; }

    private EvalContext(
        Lazy<Findings> findings, int order, BoardGoals goals,
        int maxPlayers, Lazy<BoardStructure> board, Lazy<BoardWalks> walks, Lazy<GoalDistances.GoalGround?> goalGround,
        Func<BoardStructure, MidBand?> mid, CellNav nav)
    {
        Nav = nav;
        _flow = new Lazy<CellFlow.Result>(() => CellFlow.Read(nav, () => board.Value));
        MaxPlayers = maxPlayers;
        _mid = new Lazy<MidBand?>(() => mid(board.Value));
        _walks = walks;
        _goalGround = goalGround;
        _findings = findings;
        Order = order;
        Goals = goals;
        _board = board;
    }

    /// <summary>The context for a board: the terms read its structure, its walks and its flow, and those taking a
    /// check's measure read <paramref name="findings"/>.</summary>
    public static EvalContext OfBoard(
        BoardStructure board, CellNav nav, BoardWalks walks, GoalDistances.GoalGround? goalGround, int order,
        FoldMode mode, BoardGoals goals, int maxPlayers, Func<Findings> findings) =>
        new(new Lazy<Findings>(findings), order, goals, maxPlayers, new Lazy<BoardStructure>(() => board),
            new Lazy<BoardWalks>(() => walks), new Lazy<GoalDistances.GoalGround?>(() => goalGround),
            structure => MidBand.Of(structure, mode), nav);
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

    /// <summary>The verdict where the board lies outside the limit, or null for a report.</summary>
    Severity? Verdict => Severity.Complaint;

    /// <summary>Score this term against the derived context: a distance (0 inside band; always 0 for hard) and,
    /// when the term fires, a <see cref="Violation"/>.</summary>
    TermScore Measure(EvalContext ctx);
}
