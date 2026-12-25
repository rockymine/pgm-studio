using PgmStudio.Geom;

namespace PgmStudio.Build.Paint;

/// <summary>How much ground one paint rule takes.</summary>
/// <param name="Rule">The rule's id.</param>
/// <param name="Columns">The columns it lays.</param>
/// <param name="Shadowed">The columns it meets where a rule before it in the list lays instead.</param>
/// <param name="Runs">The columns it lays as runs along X in each Z row, three integers a run, flat: the row's z,
/// the first x and the last x.</param>
/// <param name="Judged">Whether the read could tell what the rule takes.</param>
public sealed record PaintRuleClaim(string Rule, int Columns, int Shadowed, IReadOnlyList<int> Runs, bool Judged = true);

/// <summary>The ground each paint rule takes over a board's decided columns (<see cref="TerrainPainter.Decide"/>).
/// A column is the rule's that laid its surface, and every rule after that one in the column's list which meets the
/// column too is shadowed there.</summary>
public static class PaintRuleClaims
{
    /// <summary>One claim per rule with an id, in the order the rules are listed, a rule laying nothing
    /// included.</summary>
    public static IReadOnlyList<PaintRuleClaim> Of(IEnumerable<KeyValuePair<Column, ColumnDecision>> decided)
    {
        var laid = new Dictionary<string, List<Column>>(StringComparer.Ordinal);
        var shadowed = new Dictionary<string, int>(StringComparer.Ordinal);
        var listed = new List<string>();
        foreach (var (cell, decision) in decided)
        {
            if (decision.Paint.Rules is not { Count: > 0 } rules) continue;
            foreach (var rule in rules)
                if (rule.Id.Length > 0 && !laid.ContainsKey(rule.Id))
                {
                    listed.Add(rule.Id);
                    laid[rule.Id] = [];
                }
            if (decision.Rule is not { } winner) continue;
            if (winner.Id.Length > 0 && laid.TryGetValue(winner.Id, out var cells)) cells.Add(cell);
            var won = IndexOf(rules, winner);
            for (var later = won + 1; won >= 0 && later < rules.Count; later++)
                if (rules[later].Id.Length > 0 && rules[later].Meets(cell, decision.Column, decision.Sample))
                    shadowed[rules[later].Id] = shadowed.GetValueOrDefault(rules[later].Id) + 1;
        }
        return [.. listed.Select(id => new PaintRuleClaim(id, laid[id].Count, shadowed.GetValueOrDefault(id), Runs(laid[id])))];
    }

    private static int IndexOf(IReadOnlyList<PaintRule> rules, PaintRule rule)
    {
        for (var index = 0; index < rules.Count; index++)
            if (ReferenceEquals(rules[index], rule) || rule.Id.Length > 0 && rules[index].Id == rule.Id) return index;
        return -1;
    }

    private static List<int> Runs(List<Column> cells)
    {
        var runs = new List<int>();
        foreach (var row in cells.GroupBy(cell => cell.Z).OrderBy(group => group.Key))
        {
            var xs = row.Select(cell => cell.X).Order().ToList();
            var first = xs[0];
            for (var index = 1; index <= xs.Count; index++)
            {
                if (index < xs.Count && xs[index] == xs[index - 1] + 1) continue;
                runs.AddRange([row.Key, first, xs[index - 1]]);
                if (index < xs.Count) first = xs[index];
            }
        }
        return runs;
    }
}
