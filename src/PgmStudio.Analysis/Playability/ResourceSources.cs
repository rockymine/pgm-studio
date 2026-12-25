using PgmStudio.Geom;

namespace PgmStudio.Analysis.Playability;

using Dict = Dictionary<string, object?>;

/// <summary>
/// Resource-block detection for renewable auto-config: group iron/gold/diamond blocks by type, each with how many a &lt;renewable&gt; already covers.
/// </summary>
public static class ResourceSources
{
    public sealed record Block(string Type, int X, int Y, int Z);
    public sealed record BlockOut(string Type, int X, int Y, int Z);
    public sealed record TypeSummary(string Type, int Total, int Renewable, bool AllRenewable, List<BlockOut> Sources);

    /// <summary>Resource blocks (optionally inside a drawn rectangle — null bounds = whole map), each type
    /// with how many a &lt;renewable&gt; already covers. The POST /resources query for renewable auto-config;
    /// computes the renewable regions from the doc so the caller only supplies the optional bounds.</summary>
    public static List<TypeSummary> ResourcesInRegion(
        Dict data, IRegionReader regions, IEnumerable<Block> blocks, Rectangle? bounds, ColumnRect over) =>
        Summarize(blocks, bounds, RenewableRegions(data, regions, over));

    /// <summary>The columns each renewable covers, with the filter that says what it renews.</summary>
    public static List<(Columns Covered, string RenewFilter)> RenewableRegions(Dict data, IRegionReader regions, ColumnRect over) =>
        [.. MapDoc.AsList(data.GetValueOrDefault("renewables")).OfType<Dict>()
            .Select(renewable => (regions.Covered(renewable.GetValueOrDefault("region_id"), over),
                                  renewable.GetValueOrDefault("renew_filter") as string ?? ""))
            .Where(renewable => renewable.Item1 is { IsEmpty: false })
            .Select(renewable => (renewable.Item1!, renewable.Item2))];

    private static bool RenewMatches(string resourceType, string renewFilter)
        => string.IsNullOrEmpty(renewFilter) || renewFilter.ToLowerInvariant().Contains(resourceType.Replace("_block", ""));

    private static bool Covered(Block block, List<(Columns Covered, string RenewFilter)> renewables)
        => renewables.Any(r => RenewMatches(block.Type, r.RenewFilter) && r.Covered.Contains(block.X, block.Z));

    public static List<TypeSummary> Summarize(IEnumerable<Block> blocks, Rectangle? bounds, List<(Columns Covered, string RenewFilter)>? renewables = null)
    {
        renewables ??= [];
        var order = new List<string>();
        var byType = new Dictionary<string, (int total, int renewable, List<BlockOut> srcs)>();
        foreach (var b in blocks)
        {
            if (bounds is { } drawn && !RegionSpan.Contains(drawn, new Column(b.X, b.Z))) continue;
            if (!byType.TryGetValue(b.Type, out var e)) { e = (0, 0, []); order.Add(b.Type); }
            e.total++;
            if (Covered(b, renewables)) e.renewable++;
            e.srcs.Add(new BlockOut(b.Type, b.X, b.Y, b.Z));
            byType[b.Type] = e;
        }
        return order.Select(t => (t, e: byType[t]))
            .Select(x => new TypeSummary(x.t, x.e.total, x.e.renewable, x.e.renewable == x.e.total, x.e.srcs))
            .OrderBy(e => e.Type, StringComparer.Ordinal).ToList();
    }

}
