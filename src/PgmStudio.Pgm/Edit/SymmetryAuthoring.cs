namespace PgmStudio.Pgm.Editing;

using PgmStudio.Vocabulary;
using PgmStudio.Geom;
using PgmStudio.Intent;
using Dict = Dictionary<string, object?>;

/// <summary>
/// Symmetry-aware authoring: create the counterpart(s) of a source region for a symmetry mode about the
/// centre.
/// - reflections (mirror_x/z/d1/d2) persist as a native PGM <c>mirror</c> region chained by source_id;
/// - rot_180 = two perpendicular mirrors (so it emits two chained mirror regions);
/// - rot_90 has no PGM rotation type, so it <b>bakes</b> a concrete primitive with rotated geometry.
/// New regions are tracked as category "other" (until wired). n-fold rot_n (n∉{2,4}) is unsupported.
/// </summary>
public static class SymmetryAuthoring
{
    /// <summary>The symmetry a request states, refused where its mode names none.</summary>
    public static Fold Stated(string mode, double centerX, double centerZ) =>
        new(FoldModes.OfWord(mode) ?? throw MakesNoCopy(mode), centerX, centerZ);

    private static EditException MakesNoCopy(string word) => EditException.Unreadable(
        $"symmetry '{word}' is not one of {string.Join(", ", Enum.GetValues<FoldMode>().Where(mode => mode.Order() > 1).Select(mode => mode.Word()))}",
        "mode");

    /// <summary>Creates one image of a region and answers the ids it made.</summary>
    public static Dict CreateCounterpart(Dict data, string sourceId, Fold fold, string category = "other")
    {
        var regions = Regions(data);
        if (!regions.ContainsKey(sourceId)) throw EditException.NoSuchSubject($"source region '{sourceId}' does not exist");

        switch (fold.Mode)
        {
            case FoldMode.None:
                throw MakesNoCopy(FoldMode.None.Word());
            case FoldMode.Rot180:
                var m1 = MakeMirror(data, sourceId, fold with { Mode = FoldMode.MirrorX }, category);
                var m2 = MakeMirror(data, m1, fold with { Mode = FoldMode.MirrorZ }, category);
                return Result(m2, m1, m2);
            case FoldMode.Rot90:
                var baked = BakeRot90(data, sourceId, fold, category);
                return Result(baked, baked);
            default:
                var mirrored = MakeMirror(data, sourceId, fold, category);
                return Result(mirrored, mirrored);
        }
    }

    /// <summary>Creates every image of a region and answers the ids it made.</summary>
    public static Dict CreateOrbit(Dict data, string sourceId, Fold fold, string category = "other")
    {
        var regions = Regions(data);
        if (!regions.ContainsKey(sourceId)) throw EditException.NoSuchSubject($"source region '{sourceId}' does not exist");

        var created = new List<object?>();
        var from = sourceId;
        for (var made = 0; made < (fold.Mode == FoldMode.Rot90 ? 3 : 1); made++)
        {
            var copy = CreateCounterpart(data, from, fold, category);
            from = (string)copy["counterpart"]!;
            created.AddRange((List<object?>)copy["created"]!);
        }
        return new Dict { ["created"] = created };
    }

    private static string MakeMirror(Dict data, string sourceId, Fold fold, string category = "other")
    {
        var regions = Regions(data);
        var (nx, nz) = fold.Mode.Turns()[0].Normal()!.Value;
        var src = (Dict)regions[sourceId]!;
        var newId = FreshId(regions, "mirror");
        var region = new Dict
        {
            ["id"] = newId, ["type"] = "mirror", ["source_id"] = sourceId,
            ["origin"] = new Dict { ["x"] = fold.CenterX, ["y"] = 0.0, ["z"] = fold.CenterZ },
            ["normal"] = new Dict { ["x"] = nx, ["y"] = 0.0, ["z"] = nz },
        };
        if (src.GetValueOrDefault("bounds_2d") is Dict b) region["bounds_2d"] = OrbitBounds2d(b, fold);
        regions[newId] = region;
        Track(data, newId, category);
        return newId;
    }

    private static string BakeRot90(Dict data, string sourceId, Fold fold, string category = "other")
    {
        var regions = Regions(data);
        var src = (Dict)regions[sourceId]!;
        var stype = src.GetValueOrDefault("type") as string ?? "";
        if (!RegionTypes.Shapes.Contains(stype))
            throw EditException.Inapplicable(
                $"region '{sourceId}' has type '{stype}', which is not one of {string.Join(", ", RegionTypes.Shapes)}",
                EditRules.QuarterTurnOfACompound);

        var newId = FreshId(regions, stype);
        var region = new Dict { ["id"] = newId, ["type"] = stype };

        Dict Rot(Dict pt)
        {
            var turned = Stands(pt).Image(fold, 1);
            var o = new Dict { ["x"] = turned.X, ["z"] = turned.Z };
            if (pt.ContainsKey("y")) o["y"] = pt["y"];
            return o;
        }

        switch (stype)
        {
            case "rectangle": break;   // geometry is bounds_2d only
            case "cuboid":
            {
                var mn = (Dict)src["min"]!; var mx = (Dict)src["max"]!;
                var (rMinX, rMinZ, rMaxX, rMaxZ) = new Rectangle(Num(mn["x"]), Num(mn["z"]), Num(mx["x"]), Num(mx["z"])).Image(fold, 1);
                region["min"] = new Dict { ["x"] = rMinX, ["y"] = mn.GetValueOrDefault("y"), ["z"] = rMinZ };
                region["max"] = new Dict { ["x"] = rMaxX, ["y"] = mx.GetValueOrDefault("y"), ["z"] = rMaxZ };
                break;
            }
            case "cylinder":
                region["base"] = Rot((Dict)src["base"]!); region["radius"] = src["radius"];
                if (src.ContainsKey("height")) region["height"] = src["height"];
                break;
            case "circle":
                region["center"] = Rot((Dict)src["center"]!); region["radius"] = src["radius"];
                break;
            case "sphere":
                region["origin"] = Rot((Dict)src["origin"]!); region["radius"] = src["radius"];
                break;
            case "block":   // names a block, so its image is the block its middle turns into
            {
                var position = (Dict)src["position"]!;
                var stood = Stands(position);
                var (middleX, middleZ) = RegionBuilder.Held("block", stood.X, stood.Z).Image(fold, 1).Centre;
                var turned = new Dict { ["x"] = Math.Floor(middleX), ["z"] = Math.Floor(middleZ) };
                if (position.ContainsKey("y")) turned["y"] = position["y"];
                region["position"] = turned;
                break;
            }
            default:   // point
                region["position"] = Rot((Dict)src["position"]!);
                break;
        }

        if (src.GetValueOrDefault("bounds_2d") is Dict b) region["bounds_2d"] = OrbitBounds2d(b, fold);
        regions[newId] = region;
        Track(data, newId, category);
        return newId;
    }

    private static Dict OrbitBounds2d(Dict bounds, Fold fold)
    {
        var mn = bounds["min"] as Dict ?? new Dict();
        var mx = bounds["max"] as Dict ?? new Dict();
        var (minX, minZ, maxX, maxZ) = new Rectangle(
            Num(mn.GetValueOrDefault("x")), Num(mn.GetValueOrDefault("z")),
            Num(mx.GetValueOrDefault("x")), Num(mx.GetValueOrDefault("z"))).Image(fold, 1);
        return new Dict
        {
            ["min"] = new Dict { ["x"] = minX, ["z"] = minZ },
            ["max"] = new Dict { ["x"] = maxX, ["z"] = maxZ },
        };
    }

    private static Dict Result(string counterpart, params string[] created)
        => new() { ["counterpart"] = counterpart, ["created"] = created.Cast<object?>().ToList() };

    private static Dict Regions(Dict data)
    {
        if (data.GetValueOrDefault("regions") is not Dict r) { r = new Dict(); data["regions"] = r; }
        return r;
    }

    private static string FreshId(Dict regions, string prefix)
    {
        var i = 1; while (regions.ContainsKey($"{prefix}_{i}")) i++; return $"{prefix}_{i}";
    }

    private static void Track(Dict data, string id, string category)
    {
        if (data.GetValueOrDefault("region_categories") is not Dict cats) { cats = new Dict(); data["region_categories"] = cats; }
        var key = string.IsNullOrWhiteSpace(category) ? "other" : category;
        if (cats.GetValueOrDefault(key) is not List<object?> list) { list = []; cats[key] = list; }
        list.Add(id);
    }

    private static Pt Stands(Dict point) => new(Num(point.GetValueOrDefault("x")), 0, Num(point.GetValueOrDefault("z")));

    private static double Num(object? v) => v switch { double d => d, long l => l, int i => i, float f => f, _ => 0 };
}
