namespace PgmStudio.Geom;

/// <summary>Things joined by links, as groups.</summary>
internal static class Grouping
{
    /// <summary>The indices 0 to <paramref name="count"/> that <paramref name="links"/> join, each group in order and the groups by their first.</summary>
    internal static IReadOnlyList<IReadOnlyList<int>> Of(int count, IEnumerable<(int A, int B)> links)
    {
        var groupOf = Enumerable.Range(0, count).ToArray();
        foreach (var (a, b) in links)
        {
            var (kept, joined) = (Math.Min(groupOf[a], groupOf[b]), Math.Max(groupOf[a], groupOf[b]));
            for (var at = 0; at < count; at++)
                if (groupOf[at] == joined) groupOf[at] = kept;
        }
        return [.. Enumerable.Range(0, count).GroupBy(at => groupOf[at]).Select(group => (IReadOnlyList<int>)[.. group])];
    }
}
