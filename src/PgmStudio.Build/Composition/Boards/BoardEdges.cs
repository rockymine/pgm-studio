using PgmStudio.Build.Composition.Derive;
using PgmStudio.Build.Composition.Shapes;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Composition.Boards;

/// <summary>The rules on how near a goal's room other ground stands over void.</summary>
public static class BoardEdges
{
    /// <summary>How wide a negative space between a wool room or a spawn and the frontline — or another goal —
    /// must be, in blocks, the floor <c>WL12</c> measures against. A gap is crossed by jumping long before it is
    /// crossed by building, and one the attack reaches from the front deletes the approach the board was drawn
    /// around.</summary>
    public const int MinGoalSpaceBlocks = 16;

    /// <summary>The floor <c>WL20</c> measures between a wool room or a spawn and the team's own ground away
    /// from the front — its hub, an approach — in blocks. The author's number: 12 is on the low end and not a
    /// fault, since the side that jumps it is the one already standing there.</summary>
    public const int MinGoalHomeSpaceBlocks = 12;

    /// <summary>The findings on every straight run over void that ends at a goal's room.</summary>
    /// <param name="board">The structure of the board.</param>
    /// <param name="goalOwners">The owners a spawn or a wool room stands on.</param>
    public static IEnumerable<Finding> Check(BoardStructure board, IReadOnlySet<string> goalOwners)
    {
        var goalPieces = goalOwners;
        var frontPieces = board.FrontlineRuns.SelectMany(run => run.Edges).Select(edge => board.Filled[edge.Inside].Owner).ToHashSet(StringComparer.Ordinal);
        var reported = new HashSet<(string, string, int)>();
        foreach (var space in board.Spaces)
        {
            foreach (var run in space.Crossings)
            {
                var beside = new[] { run.From, run.To }.Where(goalPieces.Contains).Distinct().ToList();
                var across = new[] { run.From, run.To }.Where(end => !goalPieces.Contains(end)).ToList();
                var exposed = beside.Count > 1 || across.Any(end => end.Length == 0 || frontPieces.Contains(end));
                if (beside.Count == 0) continue;
                var (rule, floor) = exposed ? (LayoutRules.RoomFrontGapWidth, MinGoalSpaceBlocks) : (LayoutRules.RoomHomeGapWidth, MinGoalHomeSpaceBlocks);
                var crossing = run.Cells * board.Cell;
                if (crossing >= floor) continue;
                // a run any build zone reaches is a crossing the board states, and building over it is the point
                if (Enumerable.Range(0, run.Cells).Any(step => board.Build.Contains(
                        (run.X + (run.AlongX ? step : 0), run.Z + (run.AlongX ? 0 : step))))) continue;
                var pair = string.CompareOrdinal(run.From, run.To) <= 0 ? (run.From, run.To) : (run.To, run.From);
                if (!reported.Add((pair.Item1, pair.Item2, crossing))) continue;

                yield return Lint(rule,
                    $"pieces {Named(run.From)} and {Named(run.To)} have a gap "
                    + $"{crossing} blocks across between them at cell ({run.X}, {run.Z}), less than {floor} blocks",
                    new Measurement(crossing, Low: floor),
                    [.. new[] { run.From, run.To }.Where(name => name.Length > 0).Distinct()]);
            }
        }
    }

    /// <summary>A piece by its id, or the edge of the layout where a run reaches none.</summary>
    private static string Named(string pieceId) => pieceId.Length > 0 ? $"'{pieceId}'" : "the edge of the layout";

    private static Finding Lint(string rule, string msg, Measurement measured, params string[] subjects) =>
        new(rule, msg, Severity.Complaint, Subjects: subjects.Length > 0 ? subjects : null, Measured: measured);
}
