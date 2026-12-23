namespace PgmStudio.Pgm.Editing;

using Dict = Dictionary<string, object?>;

/// <summary>
/// Adds a filter to the registry. The type must be one PGM knows, and every filter or region the new one
/// names must already resolve — a filter referencing itself is refused, and <c>never</c>/<c>always</c> are
/// builtins that always do.
/// </summary>
public static class FilterEditor
{
    public static Dict CreateFilter(Dict data, Dict payload)
    {
        var filters = Filters(data);
        var fid = ((payload.GetValueOrDefault("id") as string) ?? "").Trim();
        if (fid.Length == 0)
        {
            var ftype = payload.GetValueOrDefault("type") as string ?? "filter";
            var i = 1;
            while (filters.ContainsKey($"{ftype}_{i}")) i++;
            fid = $"{ftype}_{i}";
        }
        else if (filters.ContainsKey(fid)) throw EditException.Conflict($"filter id '{fid}' is already taken", [fid]);

        Validate(data, payload, fid);
        filters[fid] = new Dict(payload) { ["id"] = fid };
        return new Dict { ["id"] = fid };
    }

    // ── reference resolution ────────────────────────────────────────────────────────
    private static HashSet<string> FilterFilterRefs(Dict f)
    {
        var refs = (f.GetValueOrDefault("children") as List<object?> ?? []).OfType<string>().ToHashSet();
        if (f.GetValueOrDefault("child") is string c && c.Length > 0) refs.Add(c);
        if (f.GetValueOrDefault("filter") is string fr && fr.Length > 0) refs.Add(fr);   // after/pulse
        return refs;
    }

    private static void Validate(Dict data, Dict payload, string selfId)
    {
        if (payload.GetValueOrDefault("type") is not string ftype || !FilterParser.Types.Contains(ftype))
            throw EditException.Unreadable($"filter type '{payload.GetValueOrDefault("type")}' is not one the studio reads", "type");
        if (FilterFilterRefs(payload).Contains(selfId)) throw EditException.Unresolved($"filter '{selfId}' names itself");
        EditException.Hold(EditFields.FilterNames, new DocumentEntry(data, payload), EditException.UnresolvedReference);
    }

    private static Dict Filters(Dict data)
    {
        if (data.GetValueOrDefault("filters") is not Dict f) { f = new Dict(); data["filters"] = f; }
        return f;
    }
}
