using PgmStudio.Vocabulary;
using PgmStudio.Geom;
using PgmStudio.Analysis.Scan;

namespace PgmStudio.Analysis.Playability;

using Dict = Dictionary<string, object?>;

/// <summary>
/// Wool source detection + availability. Operates on
/// a plain source list (block/chest/spawner) + the map doc; the parquet/DB I/O lives in the caller.
/// </summary>
public static class WoolSources
{
    /// <summary>A physical wool source, or a PGM &lt;spawner&gt; module (which carries the columns it covers).</summary>
    public sealed record Source(string Type, string Color, int X, int Y, int Z, int Count, Columns? Covered = null);

    public sealed record SourceOut(string Type, string Color, int X, int Y, int Z, int Count);
    public sealed record ColorSummary(string Color, int Total, List<string> SourceTypes, bool Repeatable, bool OneTime, List<SourceOut> Sources);
    public sealed record AvailabilityEntry(string WoolId, string Color, bool Obtainable, bool Repeatable, bool OneTime, string Severity, List<string> SourceTypes, string Message);
    public sealed record Suggestion(string Color, int Total, List<string> SourceTypes);

    // ── summaries ─────────────────────────────────────────────────────────────────

    /// <summary>Wool colours inside a drawn rectangle (world X/Z bounds) — the POST /wool-sources query.
    /// Reads the renewables from the doc, so the caller only supplies the bounds + sources.</summary>
    public static List<ColorSummary> SourcesInRegion(
        Dict data, IRegionReader regions, IEnumerable<Source> sources, Rectangle drawn, ColumnRect over) =>
        SummarizeSources(sources, Columns.Of(RegionSpan.Blocks(drawn)), Renewables(data, regions, over));

    public static List<ColorSummary> SummarizeSources(IEnumerable<Source> sources, Columns? region, IReadOnlyList<Columns> renewables)
    {
        var order = new List<string>();
        var byColor = new Dictionary<string, (int total, HashSet<string> types, bool repeatable, List<SourceOut> srcs)>();
        foreach (var s in sources)
        {
            if (!InRegion(s, region)) continue;
            if (!byColor.TryGetValue(s.Color, out var e)) { e = (0, [], false, []); order.Add(s.Color); }
            e.total += s.Count;
            e.types.Add(s.Type);
            if (IsRenewable(s, renewables)) e.repeatable = true;
            e.srcs.Add(new SourceOut(s.Type, s.Color, s.X, s.Y, s.Z, s.Count));
            byColor[s.Color] = e;
        }
        return order.Select(c => byColor[c])
            .Zip(order, (e, c) => new ColorSummary(c, e.total, e.types.OrderBy(x => x, StringComparer.Ordinal).ToList(), e.repeatable, !e.repeatable, e.srcs))
            .OrderBy(e => e.Color, StringComparer.Ordinal).ToList();
    }

    public static List<AvailabilityEntry> CheckAvailability(Dict data, IRegionReader regions, List<Source> sources, ColumnRect over)
    {
        var stated = MapDoc.AsDict(data.GetValueOrDefault("regions"));
        var renewable = Renewables(data, regions, over);
        var physical = sources.Where(s => s.Type != "pgm_spawner").ToList();
        var pgmColors = sources.Where(s => s.Type == "pgm_spawner").Select(s => s.Color).ToHashSet();
        var dyeColors = IndirectDyeColors(data);
        var outp = new List<AvailabilityEntry>();

        foreach (var w in MapDoc.AsList(data.GetValueOrDefault("wools")).OfType<Dict>())
        {
            var color = WoolColors.Nearest(w.GetValueOrDefault("color") as string ?? "");
            var roomId = w.GetValueOrDefault("wool_room_region") as string;
            var hasRoom = roomId is not null && stated.ContainsKey(roomId);
            var phys = SummarizeSources(physical, regions.Covered(roomId, over), renewable).FirstOrDefault(e => e.Color == color);
            var hasPgm = pgmColors.Contains(color);
            var woolId = w.GetValueOrDefault("id") as string ?? "";

            if (phys is null && !hasPgm)
            {
                if (dyeColors.Contains(color))
                    outp.Add(new AvailabilityEntry(woolId, color, false, false, false, "warning", ["dye_spawner"],
                        $"{color} wool has no direct source, but a dye spawner suggests an indirect sheep/dye mechanic — can't auto-verify; confirm manually"));
                else
                    outp.Add(new AvailabilityEntry(woolId, color, false, false, false, "error", [],
                        $"{color} wool has no obtainable source — add a wool spawner{(hasRoom ? "" : " (and declare its wool-room region)")}"));
                continue;
            }

            var types = (phys?.SourceTypes ?? []).Concat(hasPgm ? ["pgm_spawner"] : Array.Empty<string>()).ToList();
            var repeatable = hasPgm || (phys?.Repeatable ?? false);
            var oneTime = !repeatable;
            var joined = string.Join("/", types);
            var message = oneTime
                ? $"{color} wool is obtainable but only one-time ({joined}) — consider a renewable or spawner"
                : $"{color} wool is obtainable ({joined})";
            outp.Add(new AvailabilityEntry(woolId, color, true, repeatable, oneTime, oneTime ? "info" : "ok", types, message));
        }
        return outp;
    }

    public static List<Suggestion> SuggestWools(Dict data, IRegionReader regions, List<Source> sources, ColumnRect over)
    {
        var declared = MapDoc.AsList(data.GetValueOrDefault("wools")).OfType<Dict>()
            .Select(w => WoolColors.Nearest(w.GetValueOrDefault("color") as string ?? "")).ToHashSet();
        var renewable = Renewables(data, regions, over);
        return SummarizeSources(sources, null, renewable)
            .Where(e => !declared.Contains(e.Color))
            .Select(e => new Suggestion(e.Color, e.Total, e.SourceTypes)).ToList();
    }

    public static List<Source> PgmSpawnerSources(Dict data, IRegionReader regions, ColumnRect over)
    {
        var outp = new List<Source>();
        foreach (var sp in MapDoc.AsList(data.GetValueOrDefault("spawners")).OfType<Dict>())
        {
            var places = new[] { "spawn_region", "player_region" }.Select(key => sp.GetValueOrDefault(key)).ToList();
            var covered = places.Select(place => regions.Covered(place, over)).OfType<Columns>().Aggregate(Columns.Empty, (all, held) => all.Union(held));
            var at = covered.IsEmpty ? places.Select(place => regions.Middle(place, over)).FirstOrDefault(middle => middle is not null) ?? (0, 0) : covered.Middle;
            foreach (var item in MapDoc.AsList(sp.GetValueOrDefault("items")).OfType<Dict>())
            {
                if (!((item.GetValueOrDefault("material") as string ?? "").ToLowerInvariant().Contains("wool"))) continue;
                if (MapDoc.Num(item.GetValueOrDefault("damage")) is not { } dmg) continue;
                if (WoolColors.AtDamage((int)dmg) is not { } color) continue;
                var count = MapDoc.Num(item.GetValueOrDefault("amount")) is { } a and not 0 ? (int)a : 1;
                outp.Add(new Source("pgm_spawner", color, at.X, 0, at.Z, count, covered));
            }
        }
        return outp;
    }

    public static HashSet<string> IndirectDyeColors(Dict data)
    {
        var outp = new HashSet<string>();
        foreach (var sp in MapDoc.AsList(data.GetValueOrDefault("spawners")).OfType<Dict>())
            foreach (var item in MapDoc.AsList(sp.GetValueOrDefault("items")).OfType<Dict>())
            {
                var mat = (item.GetValueOrDefault("material") as string ?? "").ToLowerInvariant();
                if (mat.Contains("wool")) continue;
                if (!mat.Contains("ink") && !mat.Contains("dye")) continue;
                var color = MapDoc.Num(item.GetValueOrDefault("damage")) is { } d ? WoolColors.AtDyeDamage((int)d) : "black";
                if (!string.IsNullOrEmpty(color)) outp.Add(color!);
            }
        return outp;
    }

    private static IReadOnlyList<Columns> Renewables(Dict data, IRegionReader regions, ColumnRect over) =>
        [.. MapDoc.AsList(data.GetValueOrDefault("renewables")).OfType<Dict>()
            .Select(renewable => regions.Covered(renewable.GetValueOrDefault("region_id"), over)).OfType<Columns>()];

    private static bool InRegion(Source source, Columns? region) =>
        region is null || region.Contains(source.X, source.Z) || source.Covered?.Overlaps(region) == true;

    /// <summary>Whether a source gives the wool again once taken. A chest does: PGM takes a container holding
    /// objective wool when it is first opened as a wool chest and puts one back per slot every 30 seconds.</summary>
    private static bool IsRenewable(Source s, IReadOnlyList<Columns> renewables)
    {
        if (s.Type is "spawner" or "pgm_spawner" or "chest") return true;
        if (s.Type == "block") return renewables.Any(region => InRegion(s, region));
        return false;
    }

}
