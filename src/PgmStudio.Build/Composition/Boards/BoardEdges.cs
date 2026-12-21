using PgmStudio.Domain;
using PgmStudio.Build.Composition.Derive;
using PgmStudio.Build.Composition.Shapes;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Composition.Boards;

/// <summary>The rules a board's faces and gaps answer, read off its <see cref="BoardStructure"/> whatever ground
/// that was derived from: a face's front line (<c>FR8</c>, <c>FR9</c>), the narrowest run of a gap beside a goal,
/// beside a team's own ground and in a plain hole (<c>WL12</c>, <c>WL20</c>, <c>LN6</c>), and the strait between
/// the two teams of a wool board (<c>CT12</c>).</summary>
public static class BoardEdges
{
    /// <summary>The narrowest frontline a crossing may be, in blocks (the author's number). Under it a front
    /// reads as a funnel whatever share of its face it takes, which is the half <c>FR8</c>'s share cannot
    /// see.</summary>
    public const int MinFrontlineBlocks = 15;

    /// <summary>How wide a negative space between a wool room or a spawn and the frontline — or another goal —
    /// must be, in blocks, the floor <c>WL12</c> measures against. A gap is crossed by jumping long before it is
    /// crossed by building, and one the attack reaches from the front deletes the approach the board was drawn
    /// around.</summary>
    public const int MinGoalSpaceBlocks = 16;

    /// <summary>The floor <c>WL20</c> measures between a wool room or a spawn and the team's own ground away
    /// from the front — its hub, an approach — in blocks. The author's number: 12 is on the low end and not a
    /// fault, since the side that jumps it is the one already standing there.</summary>
    public const int MinGoalHomeSpaceBlocks = 12;

    /// <summary>The floor <c>LN6</c> measures for a hole touching neither, in blocks: a hole in a team's own
    /// ground is crossed on purpose and may be tighter than one beside a goal.</summary>
    public const int MinPlainSpaceBlocks = 12;

    /// <summary>The rules every board's structure answers, whatever ground it was read off: <c>FR8</c> and
    /// <c>FR9</c> on each face's front line, <c>WL12</c>, <c>WL20</c> and <c>LN6</c> on each gap's narrowest
    /// run, and, where <paramref name="strait"/> — a two-team board carrying wools — <c>CT12</c> on the strait.
    /// <paramref name="goalOwners"/> are the owners a spawn or a wool room stands on.</summary>
    public static IEnumerable<Finding> Check(BoardStructure board, IReadOnlySet<string> goalOwners, bool strait)
    {

        // A crossing spans the face it docks against on every authored board (shares read 1.00, worst
        // incidental partial 0.40); the funnel fault reads 0.25 — a 10-block zone on an 80-block face. The
        // floor sits between the two populations.
        const int realCrossing = 10;
        const double shareFloor = 1.0 / 3;
        foreach (var face in PieceInterfaces.Frontages(board))
        {
            if (face.FrontlineBlocks >= realCrossing && face.FrontlineShare < shareFloor)
                yield return Lint(LayoutRules.FrontlineShare,
                    $"piece '{face.Piece}' has front line along {face.FrontlineBlocks} of the {face.ExposedBlocks} "
                    + $"blocks of its {face.Side} side facing void, less than a third",
                    new Measurement(face.FrontlineShare, Low: shareFloor), face.Piece);

            // FR9 is the absolute floor FR8's share cannot see: a crossing narrow in blocks reads as a
            // funnel however much of its face it takes, and a 10-block front on a 10-block face passes the
            // share at 1.00. Only a face that has a frontline at all is asked.
            if (face.FrontlineBlocks > 0 && face.FrontlineBlocks < MinFrontlineBlocks)
                yield return Lint(LayoutRules.MinimumFrontline,
                    $"piece '{face.Piece}' has {face.FrontlineBlocks} blocks of front line along its {face.Side} "
                    + $"side, less than {MinFrontlineBlocks} blocks",
                    new Measurement(face.FrontlineBlocks, Low: MinFrontlineBlocks), face.Piece);
        }

        // WL12, WL20 and LN6 — how narrow a gap is. The space reader measures every straight run the terrain
        // closes at both ends, which is the line a player jumps, and names the piece at each end. A run any
        // build zone covers is not asked: building over it is what the zone states. Three floors, all in
        // blocks so they hold at any grid scale — a goal across from the frontline or another goal (WL12), a
        // goal across from its team's own ground (WL20), and the narrowest run of a hole touching no goal
        // (LN6).
        var goalPieces = goalOwners;
        var frontPieces = PieceInterfaces.Frontages(board).Where(face => face.FrontlineBlocks > 0)
            .Select(face => face.Piece).ToHashSet(StringComparer.Ordinal);
        var reported = new HashSet<(string, string, int)>();
        foreach (var space in board.Spaces)
        {
            var hole = space.Kind == NegativeSpaceKinds.Hole;
            var narrowest = space.Crossings.Count > 0 ? space.Crossings.Min(run => run.Cells) : 0;
            foreach (var run in space.Crossings)
            {
                var beside = new[] { run.From, run.To }.Where(goalPieces.Contains).Distinct().ToList();
                var across = new[] { run.From, run.To }.Where(end => !goalPieces.Contains(end)).ToList();
                var exposed = beside.Count > 1 || across.Any(end => end.Length == 0 || frontPieces.Contains(end));
                var (rule, floor) = beside.Count > 0
                    ? exposed ? (LayoutRules.RoomFrontGapWidth, MinGoalSpaceBlocks)
                        : (LayoutRules.RoomHomeGapWidth, MinGoalHomeSpaceBlocks)
                    : hole && run.Cells == narrowest ? (LayoutRules.HoleWidth, MinPlainSpaceBlocks)
                    : ("", 0);
                if (floor == 0) continue;
                var crossing = run.Cells * board.Cell;
                if (crossing >= floor) continue;
                // a run any build zone reaches is a crossing the board states, and building over it is the point
                if (Enumerable.Range(0, run.Cells).Any(step => board.Build.Contains(
                        (run.X + (run.AlongX ? step : 0), run.Z + (run.AlongX ? 0 : step))))) continue;
                var pair = string.CompareOrdinal(run.From, run.To) <= 0 ? (run.From, run.To) : (run.To, run.From);
                if (!reported.Add((pair.Item1, pair.Item2, crossing))) continue;

                yield return Lint(rule,
                    $"pieces {Named(run.From)} and {Named(run.To)} have a {(beside.Count > 0 ? "gap" : space.Kind)} "
                    + $"{crossing} blocks across between them at cell ({run.X}, {run.Z}), less than {floor} blocks",
                    new Measurement(crossing, Low: floor),
                    [.. new[] { run.From, run.To }.Where(name => name.Length > 0).Distinct()]);
            }
        }

        // CT12 judges the CTW strait: the direct crossing between the two team islands of a two-team wool
        // board. Chains over stepping stones are not straits (each hop is G5's), and a mid island between
        // the teams makes the crossing indirect by construction.
        if (strait)
            foreach (var gap in PieceInterfaces.IslandGaps(board))
            {
                if (!gap.Direct || gap.RoleA != "team" || gap.RoleB != "team") continue;
                if (gap.Blocks is >= 15 and <= 40) continue;
                yield return Lint(LayoutRules.TeamGapWidth,
                    $"team sides of pieces {Wording.Ids(gap.PiecesA)} and of pieces {Wording.Ids(gap.PiecesB)} have a gap of "
                    + $"{gap.Blocks} blocks between them, " + Wording.Beyond(gap.Blocks, 15, 40),
                    new Measurement(gap.Blocks, 15, 40), [.. gap.PiecesA.Concat(gap.PiecesB)]);
            }
    }

    /// <summary>A piece by its id, or the edge of the layout where a run reaches none.</summary>
    private static string Named(string pieceId) => pieceId.Length > 0 ? $"'{pieceId}'" : "the edge of the layout";

    private static Finding Lint(string rule, string msg, Measurement measured, params string[] subjects) =>
        new(rule, msg, Severity.Complaint, Subjects: subjects.Length > 0 ? subjects : null, Measured: measured);
}
