using PgmStudio.Geom;
using PgmStudio.Vocabulary;
namespace PgmStudio.Pgm.Editing;

using Dict = Dictionary<string, object?>;

/// <summary>
/// Region CRUD + grouping. Regions are an id-keyed dict
/// of canonical region dicts; compound children are string-id refs into that registry.
/// </summary>
public static class RegionEditor
{
    private static readonly HashSet<string> CreateTypes = ["rectangle", "cuboid", "point", "block", "cylinder", "circle"];
    private static readonly HashSet<string> CompoundTypes = ["union", "complement", "intersect", "negative"];

    public static Dict CreateRegion(Dict data, Dict payload)
    {
        var type = payload.GetValueOrDefault("type") as string ?? "rectangle";
        if (!CreateTypes.Contains(type)) throw EditException.Unreadable($"region type '{type}' is not one the studio reads", "type");
        var regions = Regions(data);

        var id = ((payload.GetValueOrDefault("id") as string) ?? "").Trim();
        if (id.Length == 0)
        {
            var prefix = type == "rectangle" ? "region" : type;
            var i = 1; while (regions.ContainsKey($"{prefix}_{i}")) i++;
            id = $"{prefix}_{i}";
        }
        else if (regions.ContainsKey(id)) throw EditException.Conflict($"region id '{id}' is already taken", [id]);

        var coords = payload.GetValueOrDefault("coords") as Dict;
        if (coords is null) throw EditException.Unreadable("the request states no `coords`", "coords");

        try { regions[id] = RegionBuilder.BuildRegionDict(type, coords, id); }
        catch (EditException) { throw; }
        catch (Exception) { throw EditException.Unreadable($"the request's `coords` is not a {type} region", "coords"); }

        TrackCategory(data, payload.GetValueOrDefault("category") as string ?? "other", id);
        return new Dict { ["id"] = id };
    }

    /// <summary>Write under <paramref name="id"/> the region holding exactly a ring's blocks, as rectangles and half planes.</summary>
    public static void CreatePolygon(Dict data, string id, IReadOnlyList<(int X, int Z)> corners, string category,
                                     (double MinY, double MaxY)? height = null)
    {
        var regions = Regions(data);
        if (regions.ContainsKey(id)) throw EditException.Conflict($"region id '{id}' is already taken", [id]);
        var pieces = HalfPlanes.Cover(corners);
        if (pieces.Count == 0) throw EditException.Unreadable($"the ring of '{id}' holds no area", "points");

        var pieceIds = new List<object?>();
        for (var at = 0; at < pieces.Count; at++)
        {
            var pieceId = pieces.Count == 1 ? id : $"__{id}-piece-{at + 1}";
            WritePiece(regions, pieceId, pieces[at], height);
            pieceIds.Add(pieceId);
        }
        if (pieces.Count > 1)
        {
            var (bounds, _, _, _, _) = RegionBuilder.BuildUnionBounds(pieceIds.Select(pieceId => (Dict)regions[(string)pieceId!]!));
            regions[id] = new Dict { ["id"] = id, ["type"] = "union", ["children"] = pieceIds, ["bounds_2d"] = bounds };
        }
        TrackCategory(data, category, id);
    }

    private static void WritePiece(Dict regions, string pieceId, ConvexPiece piece, (double MinY, double MaxY)? height)
    {
        var box = piece.Bounds;
        var coords = new Dict { ["min_x"] = box.MinX, ["min_z"] = box.MinZ, ["max_x"] = box.MaxX, ["max_z"] = box.MaxZ };
        if (height is { } span) { coords["min_y"] = span.MinY; coords["max_y"] = span.MaxY; }
        var type = height is null ? "rectangle" : "cuboid";
        if (piece.Halves.Count == 0)
        {
            regions[pieceId] = RegionBuilder.BuildRegionDict(type, coords, pieceId);
            return;
        }

        var boundsId = $"__{pieceId.TrimStart('_')}-bounds";
        regions[boundsId] = RegionBuilder.BuildRegionDict(type, coords, boundsId);
        var children = new List<object?> { boundsId };
        for (var at = 0; at < piece.Halves.Count; at++)
        {
            var half = piece.Halves[at];
            var halfId = $"__{pieceId.TrimStart('_')}-half-{at + 1}";
            regions[halfId] = new Dict
            {
                ["id"] = halfId, ["type"] = "half",
                ["origin"] = new Dict { ["x"] = half.OriginX, ["y"] = 0.0, ["z"] = half.OriginZ },
                ["normal"] = new Dict { ["x"] = (double)half.NormalX, ["y"] = 0.0, ["z"] = (double)half.NormalZ },
            };
            children.Add(halfId);
        }
        regions[pieceId] = new Dict
        {
            ["id"] = pieceId, ["type"] = "intersect", ["children"] = children,
            ["bounds_2d"] = ((Dict)regions[boundsId]!)["bounds_2d"],
        };
    }

    /// <summary>Put a one-block region at <paramref name="location"/>, creating it where the id names none
    /// and moving it where it does. What a monument's <c>&lt;block&gt;</c> is written and moved by: a wool
    /// referencing a region carries its position <b>in the region</b>, so the region is where the coordinate
    /// has to land for the server to read it.</summary>
    public static void PlaceBlock(Dict data, string regionId, Dict location, string category)
    {
        var regions = Regions(data);
        if (regions.TryGetValue(regionId, out var found) && found is Dict region
            && region.GetValueOrDefault("type") as string == "block")
        {
            RegionBuilder.ApplyCoordUpdate(region, "block", location);
            return;
        }
        if (regions.ContainsKey(regionId)) return;   // the id names something that is not a block: leave it
        CreateRegion(data, new Dict
        {
            ["type"] = "block", ["id"] = regionId, ["category"] = category, ["coords"] = location,
        });
    }

    /// <summary>The id that names <paramref name="childIds"/> together: the one region itself where there is one,
    /// and a union of them written under <paramref name="id"/> where there are several. A union of one region is
    /// that region under a second name, so a caller states its rules over whatever id this answers. Nothing is
    /// written for none, and <paramref name="id"/> is answered.</summary>
    public static string Gather(Dict data, string id, IReadOnlyList<string> childIds)
    {
        var regions = Regions(data);
        if (childIds.Count == 1) return childIds[0];
        if (childIds.Count == 0) return id;
        var (bounds, _, _, _, _) = RegionBuilder.BuildUnionBounds(childIds.Select(c => (Dict)regions[c]!));
        var union = new Dict { ["id"] = id, ["type"] = "union", ["children"] = childIds.Cast<object?>().ToList() };
        if (bounds is not null) union["bounds_2d"] = bounds;
        regions[id] = union;
        return id;
    }

    public static void GroupRegions(Dict data, Dict payload)
    {
        var compType = ((payload.GetValueOrDefault("type") as string) ?? "union").Trim();
        if (compType.Length == 0) compType = "union";
        if (!CompoundTypes.Contains(compType)) throw EditException.Unreadable($"region type '{compType}' is not one of {string.Join(", ", CompoundTypes)}", "type");

        var childIds = (payload.GetValueOrDefault("child_ids") as List<object?> ?? []).Select(c => c?.ToString() ?? "").ToList();
        var minChildren = compType == "negative" ? 1 : 2;
        if (childIds.Count < minChildren) throw EditException.Inapplicable(
            $"the {compType} region holds {Wording.Count(childIds.Count, "region")}, less than {minChildren}",
            EditRules.Inapplicable);

        var regions = Regions(data);
        var missing = childIds.Where(c => !regions.ContainsKey(c)).ToList();
        if (missing.Count > 0) throw EditException.NoSuchSubject($"the document has no region {Wording.Ids(missing)}", missing);

        var compoundId = ((payload.GetValueOrDefault("id") as string) ?? "").Trim();
        if (compoundId.Length == 0) { var i = 1; while (regions.ContainsKey($"{compType}_{i}")) i++; compoundId = $"{compType}_{i}"; }
        else if (regions.ContainsKey(compoundId)) throw EditException.Conflict($"region id '{compoundId}' is already taken", [compoundId]);

        var (bounds, _, _, _, _) = RegionBuilder.BuildUnionBounds(childIds.Select(c => (Dict)regions[c]!));
        var compound = new Dict { ["id"] = compoundId, ["type"] = compType, ["children"] = childIds.Cast<object?>().ToList() };
        if (bounds is not null) compound["bounds_2d"] = bounds;
        regions[compoundId] = compound;
        TrackCategory(data, "other", compoundId);
    }

    public static Dict DeleteRegion(Dict data, string regionId)
    {
        var regions = Regions(data);
        if (!regions.ContainsKey(regionId)) throw EditException.NoSuchSubject($"region '{regionId}' does not exist");

        var subtreeIds = CollectSubtreeIds(regions, regionId);
        var subtreeSet = subtreeIds.ToHashSet();
        foreach (var rid in subtreeIds) regions.Remove(rid);
        foreach (var (_, ids) in Categories(data)) ids.RemoveAll(rid => rid is string s && subtreeSet.Contains(s));
        RemoveInlineChildren(regions, subtreeSet);

        return [];
    }

    public static Dict PatchRegion(Dict data, string regionId, Dict payload)
    {
        var coords = payload.GetValueOrDefault("coords") as Dict;
        if (string.IsNullOrEmpty(payload.GetValueOrDefault("id") as string) && coords is null)
            throw EditException.Unreadable("the request states neither `id` nor `coords`");

        var regions = Regions(data);
        if (!regions.TryGetValue(regionId, out var regObj) || regObj is not Dict region) throw EditException.NoSuchSubject($"region '{regionId}' does not exist");

        var newId = ((payload.GetValueOrDefault("id") as string) ?? "").Trim();
        if (newId.Length > 0 && newId != regionId)
        {
            if (regions.ContainsKey(newId)) throw EditException.Conflict($"region id '{newId}' is already taken", [newId]);
            regions[newId] = region; regions.Remove(regionId); region["id"] = newId;
            foreach (var (_, ids) in Categories(data)) for (var i = 0; i < ids.Count; i++) if (ids[i] as string == regionId) ids[i] = newId;
            foreach (var r in regions.Values.OfType<Dict>()) RenameInChildren(r, regionId, newId);
            var spawns = (data.GetValueOrDefault("spawns") as List<object?> ?? []).Append(data.GetValueOrDefault("observer_spawn"));
            foreach (var entry in spawns.OfType<Dict>().SelectMany(DocAccess.SpawnRegions))
                if (entry.GetValueOrDefault("region") as string == regionId) entry["region"] = newId;
            foreach (var wool in (data.GetValueOrDefault("wools") as List<object?> ?? []).OfType<Dict>())
                if (wool.GetValueOrDefault("wool_room_region") as string == regionId) wool["wool_room_region"] = newId;
            regionId = newId;
        }

        Dict? updatedBounds = null;
        if (coords is not null)
            updatedBounds = RegionBuilder.ApplyCoordUpdate(region, region.GetValueOrDefault("type") as string ?? "", coords);

        if (updatedBounds is not null)
        {
            var mn = (Dict)updatedBounds["min"]!; var mx = (Dict)updatedBounds["max"]!;
            return new Dict { ["bounds"] = new Dict { ["min_x"] = mn["x"], ["min_z"] = mn["z"], ["max_x"] = mx["x"], ["max_z"] = mx["z"] } };
        }
        return new Dict();
    }

    // ── helpers ───────────────────────────────────────────────────────────────────
    private static Dict Regions(Dict data)
    {
        if (data.GetValueOrDefault("regions") is Dict d) return d;
        if (data.GetValueOrDefault("regions") is List<object?> list)
        {
            var dict = new Dict();
            foreach (var r in list.OfType<Dict>()) if (r.GetValueOrDefault("id") is string id && id.Length > 0) dict[id] = r;
            data["regions"] = dict; return dict;
        }
        var fresh = new Dict(); data["regions"] = fresh; return fresh;
    }

    private static Dict Region(Dict data, string id)
        => Regions(data).GetValueOrDefault(id) as Dict ?? throw EditException.NoSuchSubject($"region '{id}' does not exist");

    private static string ChildId(object? child) => child switch { string s => s, Dict d => d.GetValueOrDefault("id") as string ?? "", _ => "" };

    private static List<string> CollectSubtreeIds(Dict regions, string regionId)
    {
        var result = new List<string> { regionId };
        if (regions.GetValueOrDefault(regionId) is Dict r)
            foreach (var child in r.GetValueOrDefault("children") as List<object?> ?? [])
            {
                var cid = ChildId(child);
                if (cid.Length > 0 && regions.ContainsKey(cid)) result.AddRange(CollectSubtreeIds(regions, cid));
            }
        return result;
    }

    private static void RemoveInlineChildren(Dict regions, HashSet<string> idsToRemove)
    {
        foreach (var region in regions.Values.OfType<Dict>())
            if (region.GetValueOrDefault("children") is List<object?> children)
                region["children"] = children.Where(c => !idsToRemove.Contains(ChildId(c))).ToList();
    }

    private static void RenameInChildren(Dict region, string oldId, string newId)
    {
        if (region.GetValueOrDefault("children") is not List<object?> children) return;
        for (var i = 0; i < children.Count; i++)
            if (children[i] is string s) { if (s == oldId) children[i] = newId; }
            else if (children[i] is Dict d) { if (d.GetValueOrDefault("id") as string == oldId) d["id"] = newId; RenameInChildren(d, oldId, newId); }
    }

    // region_categories is an editor-only undo hint; it is not persisted (FromDict drops it).
    private static Dict CategoriesDict(Dict data)
    {
        if (data.GetValueOrDefault("region_categories") is not Dict d) { d = new Dict(); data["region_categories"] = d; }
        return d;
    }

    private static IEnumerable<(string cat, List<object?> ids)> Categories(Dict data)
        => CategoriesDict(data).Where(kv => kv.Value is List<object?>).Select(kv => (kv.Key, (List<object?>)kv.Value!));

    private static void TrackCategory(Dict data, string category, string id)
    {
        var cats = CategoriesDict(data);
        if (cats.GetValueOrDefault(category) is not List<object?> list) { list = []; cats[category] = list; }
        list.Add(id);
    }

    private static void EnsureCategorised(Dict data, string id)
    {
        if (!Categories(data).Any(c => c.ids.Contains(id))) TrackCategory(data, "other", id);
    }
}
