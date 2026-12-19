namespace PgmStudio.Geom.Algorithms;

/// <summary>The parts a set of numbered items falls into when some pairs of them are joined.</summary>
public static class Partition
{
    /// <summary>The part of each of <paramref name="count"/> items, parts numbered in order of their first item.</summary>
    public static int[] Labels(int count, IEnumerable<(int A, int B)> joined)
    {
        var parent = Enumerable.Range(0, count).ToArray();
        int Root(int item)
        {
            while (parent[item] != item) item = parent[item] = parent[parent[item]];
            return item;
        }
        foreach (var (first, second) in joined)
        {
            var (low, high) = (Root(first), Root(second));
            if (low != high) parent[Math.Max(low, high)] = Math.Min(low, high);
        }
        var number = new Dictionary<int, int>();
        return [.. Enumerable.Range(0, count).Select(item => number.TryGetValue(Root(item), out var part) ? part : number[Root(item)] = number.Count)];
    }

    /// <summary>The items of each part, parts in order of their first item and items ascending.</summary>
    public static List<List<int>> Of(int count, IEnumerable<(int A, int B)> joined)
    {
        var labels = Labels(count, joined);
        var parts = new List<List<int>>();
        for (var item = 0; item < count; item++)
        {
            if (labels[item] == parts.Count) parts.Add([]);
            parts[labels[item]].Add(item);
        }
        return parts;
    }
}
