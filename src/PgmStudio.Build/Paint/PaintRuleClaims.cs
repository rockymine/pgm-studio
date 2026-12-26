using PgmStudio.Geom;

namespace PgmStudio.Build.Paint;

/// <summary>How much ground one paint rule takes.</summary>
/// <param name="Rule">The rule's id.</param>
/// <param name="Columns">The columns that show it.</param>
/// <param name="Shadowed">The columns a later rule lies over it.</param>
/// <param name="Runs">Its columns as z, first x, last x.</param>
/// <param name="Judged">Whether this read judged the rule.</param>
public sealed record PaintRuleClaim(string Rule, int Columns, int Shadowed, IReadOnlyList<int> Runs, bool Judged = true)
{
    /// <summary>What the rule paints, in words.</summary>
    public string Paints { get; init; } = "";
}

/// <summary>What is left to see of each paint rule once every later one lies over it.</summary>
public static class PaintRuleClaims
{
    /// <summary>One claim for each rule with an id, in the order of the rules.</summary>
    /// <param name="laid">Each rule with its columns, or null where they are not known.</param>
    public static IReadOnlyList<PaintRuleClaim> Of(IReadOnlyList<(string Rule, Columns? Columns)> laid)
    {
        var (claims, over) = (new List<PaintRuleClaim>(), Columns.Empty);
        foreach (var (rule, columns) in laid.Reverse())
        {
            if (columns is not { } taken) claims.Add(new PaintRuleClaim(rule, 0, 0, [], Judged: false));
            else
            {
                var shown = taken.Except(over);
                claims.Add(new PaintRuleClaim(rule, shown.Count, taken.Count - shown.Count, Runs(shown)));
                over = over.Union(taken);
            }
        }
        return [.. claims.Where(claim => claim.Rule.Length > 0).Reverse()];
    }

    private static List<int> Runs(Columns cells)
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
