using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using PgmStudio.Build.Masks;
using PgmStudio.Build.Paint;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Migrations;

/// <summary>Splits a house style as it was stored until M0156 into a form and a paint.</summary>
public static class HouseSplit
{
    private const int HighestCourse = 255;

    private static readonly string[] Kinds = [BlockGroups.Planks, BlockGroups.Stairs, BlockGroups.Slabs];

    private static readonly string[] RoofWords = ["gable", "flat", "hip", "gambrel", "shed", "saltbox"], SideWords = ["north", "south", "west", "east"],
        DoorWords = ["air", "web", "stainedGlass", "stainedGlassPane", "oakDoor", "spruceDoor", "darkOakDoor"], WindowWords = ["none", "stairLattice", "slabBanded", "pane", "open", "arched"],
        HeadWords = ["none", "arched"], FillWords = ["upperSlab", "solid"];

    private sealed record Coat(List<string> Parts, int? From, int? To, string? Only, JsonNode Material);

    private sealed record Level(int Floor, int Clear, bool Topmost, JsonObject Wall, JsonNode? Post, JsonNode? Head, JsonObject Windows, JsonObject? Surface, JsonNode? Deck, JsonObject? Bays)
    {
        public int Courses => Clear + (Topmost && Head is null ? 0 : 1);

        public bool IsHead(int course) => Head is not null && course == Clear + 1;
    }

    /// <summary>The form and the paint of a stored style; the style itself is left as it was.</summary>
    /// <param name="stored">The style, in any shape it was ever stored in.</param>
    public static (JsonObject Form, JsonArray Paint) Of(JsonObject stored)
    {
        var style = (JsonObject)stored.DeepClone();
        OldHouseStyle.Upgrade(style);
        Spell(style);
        var levels = LevelsOf(style);
        return (Form(style, levels), Paint(style, levels));
    }

    private static void Spell(JsonObject style)
    {
        var (roof, doorway, porch) = (style["roof"], style["doorway"], style["porch"]);
        foreach (var (holder, field, words) in ((JsonNode?, string, string[])[])
            [(roof, "form", RoofWords), (porch, "roof", RoofWords), (porch, "edge", SideWords), (style, "front", SideWords), (doorway, "door", DoorWords),
             ((doorway as JsonObject)?["head"], "form", HeadWords), ((doorway as JsonObject)?["head"], "fill", FillWords),
             ((roof as JsonObject)?["gableWindows"], "form", WindowWords), (style["windows"], "form", WindowWords),
             .. (style["storeys"] as JsonArray ?? []).Select(storey => ((storey as JsonObject)?["windows"], "form", WindowWords))])
            if (holder is JsonObject stated && Number(stated[field], -1) is >= 0 and var at && at < words.Length) stated[field] = words[at];
    }

    private static List<Level> LevelsOf(JsonObject style)
    {
        var (wall, foundation) = (Part(style["wall"], Solid(5, 1), 5), style["foundation"] as JsonObject);
        var (post, head) = (style.ContainsKey("post") ? style["post"] : Solid(Blocks.Log, 0), style["head"]);
        var (windows, surface, deck) = (Object(style["windows"]), foundation?["surface"] as JsonObject, Course(Plate(style), 0));
        var stated = (style["storeys"] as JsonArray ?? []).Select(Object).ToList();
        if (stated.Count == 0) stated.Add(new JsonObject { ["clear"] = Number(wall["extent"], 1) });

        var (levels, floor) = (new List<Level>(), 0);
        foreach (var (at, storey) in stated.Index())
        {
            var level = new Level(floor, Math.Max(3, Number(storey["clear"], 3)), at == stated.Count - 1,
                storey["wall"] is JsonObject own ? Part(own, Solid(5, 1), 5) : wall, storey["post"] ?? post, storey["head"] ?? head,
                storey["windows"] as JsonObject ?? windows, at == 0 ? surface : storey["surface"] as JsonObject ?? surface, at == 0 ? deck : storey["deck"] ?? deck,
                storey["bays"] as JsonObject);
            levels.Add(level);
            floor += level.Courses;
        }
        return levels;
    }

    private static JsonObject Form(JsonObject style, List<Level> levels)
    {
        var (foundation, plate, roof) = (Object(style["foundation"]), Plate(style), Object(style["roof"]));
        var form = new JsonObject
        {
            ["foundation"] = new JsonObject
            {
                ["depth"] = IsAir(Course(plate, 0)) ? 0 : Math.Max(1, Number(plate["extent"], 1)), ["footing"] = foundation["footing"] is not null,
            },
            ["storeys"] = new JsonArray([.. levels.Select(Storey)]),
            ["roof"] = new JsonObject
            {
                ["form"] = roof["form"]?.DeepClone() ?? "gable", ["pitch"] = Number(roof["pitch"], 1), ["laid"] = Laid(roof), ["overhang"] = Number(roof["overhang"], 1),
                ["ridgeCap"] = Holds(roof["ridgeCap"]), ["ridgeSlab"] = IsCut(Holds(roof["ridgeCap"]) ? Verge(roof) : Body(roof)), ["hole"] = Holds(roof["hole"]),
                ["gableWindows"] = Window(Object(roof["gableWindows"]), null),
            },
        };
        if (style["porch"] is JsonObject porch)
            form["porch"] = new JsonObject
            {
                ["depth"] = Number(porch["depth"], 2), ["inset"] = Number(porch["inset"], 0), ["edge"] = porch["edge"]?.DeepClone(),
                ["roof"] = porch["roof"]?.DeepClone() ?? "gable", ["rail"] = Number(porch["railBlock"], Blocks.OakFence) > 0,
            };
        if (style["front"] is { } front) form["front"] = front.DeepClone();
        form["beams"] = Beams(style) is { } beams ? Math.Max(0, Number(beams["reach"], 1)) : 0;

        var (doorway, over) = (Object(style["doorway"]), Object((style["doorway"] as JsonObject)?["head"]));
        var fill = Whole(over["fillBlock"], Blocks.WoodenSlab, over["fillData"]).Slab ? over["fill"]?.DeepClone() ?? "upperSlab" : "solid";
        form["doorway"] = new JsonObject
        {
            ["door"] = DoorOf(doorway) is null ? doorway["door"]?.DeepClone() ?? "air" : "oakDoor",
            ["head"] = new JsonObject { ["form"] = over["form"]?.DeepClone() ?? "none", ["fill"] = fill },
            ["width"] = doorway["width"]?.DeepClone(), ["height"] = Number(doorway["height"], 3),
        };
        return form;
    }

    private static JsonNode Storey(Level level)
    {
        var storey = new JsonObject { ["clear"] = level.Clear };
        var open = Enumerable.Range(1, level.Courses).Where(course => !level.IsHead(course) && IsAir(Course(level.Wall, course - 1))).ToList();
        if (open.Count > 0) storey["open"] = new JsonObject { ["from"] = open[0], ["to"] = open[^1] };
        storey["posts"] = level.Post is not null && !IsAir(level.Post);
        storey["bays"] = level.Bays is { } bays ? Math.Max(2, Number(bays["period"], 4)) : 0;
        storey["head"] = level.Head is not null;
        storey["windows"] = Window(level.Windows, level.Wall);
        storey["border"] = level.Surface?["border"] is null ? 0 : Math.Max(1, Number(level.Surface["borderWidth"], 1));
        storey["inlay"] = level.Surface?["inlay"] is null ? 0 : Math.Max(1, Number(level.Surface["inlayInset"], 2));
        return storey;
    }

    private static JsonObject Window(JsonObject windows, JsonObject? wall)
    {
        var (form, width, spacing) = (windows["form"]?.DeepClone() ?? "none", Number(windows["width"], 2), Number(windows["spacing"], 3));
        if (wall is not null && Number(windows["hostBlock"], -1) is >= 0 and var host)
        {
            var behind = Course(wall, Math.Max(1, Number(windows["sill"], 2)) - 1);
            if (!Lays(behind, host, Number(windows["hostData"], 0))) form = "none";
            else if (Word(behind, "kind") == "wallRun" && behind["runs"] is JsonArray runs)
                spacing = Math.Max(spacing, 2 * runs.Sum(run => Number(Object(run)["length"], 1)) - width);
        }
        return new JsonObject { ["form"] = form, ["sill"] = Number(windows["sill"], 2), ["width"] = width, ["height"] = Number(windows["height"], 2), ["spacing"] = spacing };
    }

    private static JsonArray Paint(JsonObject style, List<Level> levels)
    {
        var coats = Joined(Seen([.. Walls(style, levels), .. Roof(style, levels[^1]), .. Fittings(style, levels[0])], style));
        var rules = new JsonArray();
        var taken = new HashSet<string>(StringComparer.Ordinal);
        foreach (var coat in coats)
        {
            var masks = new JsonArray(new JsonObject { ["kind"] = MaskKinds.Blocks, ["parts"] = new JsonArray([.. coat.Parts.Select(part => (JsonNode)part)]) });
            if (coat.From is not null || coat.To is not null)
            {
                var height = new JsonObject { ["kind"] = MaskKinds.Height };
                if (coat.From is { } from) height["from"] = from;
                if (coat.To is { } to) height["to"] = to;
                masks.Add(height);
            }
            if (coat.Only is { } group) masks.Add(new JsonObject { ["kind"] = MaskKinds.Blocks, ["groups"] = new JsonArray(group) });
            rules.Add(new JsonObject { ["id"] = Free(coat.Parts[0]), ["masks"] = masks, ["material"] = coat.Material.DeepClone() });
        }
        foreach (var own in (style["paint"] as JsonArray ?? []).OfType<JsonObject>())
        {
            var rule = (JsonObject)own.DeepClone();
            rule["id"] = Free(Word(own, "id") ?? "paint");
            rules.Add(rule);
        }
        return rules;

        string Free(string name)
        {
            var free = name;
            for (var number = 2; !taken.Add(free); number++) free = $"{name}-{number}";
            return free;
        }
    }

    private static IEnumerable<Coat> Walls(JsonObject style, List<Level> levels)
    {
        var (plate, footing) = (Plate(style), (style["foundation"] as JsonObject)?["footing"]);
        var depth = Math.Max(1, Number(plate["extent"], 1));
        foreach (var coat in Layered(StampParts.Foundation, [.. Enumerable.Range(0, depth).Select(step => (-step, Course(plate, step)))], 1 - depth)) yield return coat;
        if (footing is not null) yield return new Coat([StampParts.Footing], null, null, null, footing);

        foreach (var coat in Layered(StampParts.Floor, [.. levels.Select(level => (level.Floor, level.Surface?["field"] ?? level.Deck!))])) yield return coat;
        foreach (var (part, name) in new[] { (StampParts.Border, "border"), (StampParts.Inlay, "inlay") })
            foreach (var coat in Layered(part, [.. levels.Where(level => level.Surface?[name] is not null).Select(level => (level.Floor, level.Surface![name]!))])) yield return coat;

        foreach (var coat in Layered(StampParts.Wall, [.. Each((level, course) => level.IsHead(course) ? null : Course(level.Wall, course - 1))])) yield return coat;
        foreach (var coat in Layered(StampParts.Head, [.. Each((level, course) => level.IsHead(course) ? level.Head : null)])) yield return coat;
        foreach (var coat in Layered(StampParts.Post, [.. Each((level, _) => level.Post)])) yield return coat;
        foreach (var coat in Layered(StampParts.Bay, [.. Each((level, course) => level.Bays is { } bays ? bays["post"] ?? level.Post ?? Course(level.Wall, course - 1) : null)])) yield return coat;
        foreach (var coat in Layered(StampParts.Window, [.. Each((level, _) => Pane(level.Windows, level.Wall))])) yield return coat;

        IEnumerable<(int, JsonNode)> Each(Func<Level, int, JsonNode?> laid) =>
            from level in levels
            from course in Enumerable.Range(1, level.Courses)
            let material = laid(level, course)
            where material is not null
            select (level.Floor + course, material);
    }

    private static JsonNode? Pane(JsonObject windows, JsonObject? wall)
    {
        var (form, pane) = (Word(Window(windows, wall), "form") ?? "none", Whole(windows["block"], Blocks.GlassPane, windows["data"]).Material);
        if (form is "none" or "open") return null;
        return form == "pane" && Blocks.Is(Number(pane["id"], 0), Number(pane["data"], 0), BlockTag.Full) ? Solid(Blocks.GlassPane, 0) : pane;
    }

    private static IEnumerable<Coat> Layered(string part, List<(int Course, JsonNode Material)> courses, int? lowest = null)
    {
        foreach (var hole in courses.Where(course => (part == StampParts.Floor && course.Course > 0 || part is StampParts.Head or StampParts.Bay) && IsAir(course.Material)))
            yield return new Coat([part], hole.Course, hole.Course, null, hole.Material);
        var runs = Runs([.. courses.Where(course => !IsAir(course.Material)).OrderBy(course => course.Course)]);
        if (runs.Count == 0) yield break;
        var most = runs.GroupBy(run => run.Material.ToJsonString()).MaxBy(same => same.Sum(run => run.To - run.From + 1))!.First().Material;
        var others = runs.Where(run => !JsonNode.DeepEquals(run.Material, most)).ToList();
        if (others.Count == 0 && !HoldsAir(most)) yield return new Coat([part], lowest, null, null, most);
        else if (others.Count < 2 && !HoldsAir(most) && !IsLog(most))
        {
            yield return new Coat([part], lowest, null, null, most);
            foreach (var (from, to, material) in others) yield return new Coat([part], from, to, null, material);
        }
        else if (runs.Count == 1) yield return new Coat([part], runs[0].From, runs[0].To, null, runs[0].Material);
        else yield return new Coat([part], lowest, null, null, Banded(runs));
    }

    private static List<(int From, int To, JsonNode Material)> Runs(List<(int Course, JsonNode Material)> laid)
    {
        var runs = new List<(int From, int To, JsonNode Material)>();
        foreach (var (course, material) in laid)
            if (runs.Count > 0 && JsonNode.DeepEquals(runs[^1].Material, material)) runs[^1] = runs[^1] with { To = course };
            else runs.Add((course, course, material));
        return runs;
    }

    private static JsonObject Banded(List<(int From, int To, JsonNode Material)> runs)
    {
        List<(JsonNode Material, int Thickness)> bands = [.. runs.Index().Select(run =>
            (run.Item.Material, (run.Index == runs.Count - 1 ? run.Item.To + 1 : runs[run.Index + 1].From) - run.Item.From))];
        var period = Enumerable.Range(2, Math.Max(0, bands.Count / 2 - 1)).FirstOrDefault(count => bands.Index().Skip(count).All(band =>
            JsonNode.DeepEquals(band.Item.Material, bands[band.Index - count].Material)
            && (band.Item.Thickness == bands[band.Index - count].Thickness || (band.Index == bands.Count - 1 && band.Item.Thickness < bands[band.Index - count].Thickness))));
        var stated = period > 0 ? bands[..period] : bands;
        var banded = new JsonObject
        {
            ["kind"] = "banded",
            ["stack"] = new JsonObject
            {
                ["bands"] = new JsonArray([.. stated.Select(band => new JsonObject { ["material"] = band.Material.DeepClone(), ["thickness"] = band.Thickness })]),
                ["ending"] = period > 0 ? "cycle" : "hold",
            },
            ["axis"] = "height",
        };
        if (runs[0].From != 0) banded["from"] = runs[0].From;
        return banded;
    }

    private static IEnumerable<Coat> Roof(JsonObject style, Level top)
    {
        var (roof, porch) = (Object(style["roof"]), style["porch"] as JsonObject);
        List<string> slopes = porch is null ? [StampParts.Roof] : [StampParts.Roof, StampParts.Canopy];
        List<string> edges = porch is null ? [StampParts.Verge] : [StampParts.Verge, StampParts.CanopyVerge];
        yield return Over([.. slopes, .. edges], Body(roof));
        if (Laid(roof) == "stairs") yield return new Coat([.. slopes, .. edges], null, null, BlockGroups.Stairs, Whole(roof["stair"], Blocks.OakStairs, null).Material);
        if (Laid(roof) == "slabs") yield return new Coat([.. slopes, .. edges], null, null, BlockGroups.Slabs, Whole(roof["slab"], Blocks.WoodenSlab, roof["slabData"]).Material);
        yield return Over(edges, Verge(roof));
        if (porch?["canopy"] is { } canopy) yield return Over([StampParts.Canopy, StampParts.CanopyVerge], canopy);
        yield return new Coat([StampParts.Gable], null, null, null, roof["gable"] ?? Course(top.Wall, Math.Max(1, Number(top.Wall["extent"], 1)) - 1));
        if (Pane(Object(roof["gableWindows"]), null) is { } pane) yield return new Coat([StampParts.GableWindow], null, null, null, pane);

        static Coat Over(List<string> parts, JsonNode material) => new(parts, null, null, IsAir(material) ? BlockGroups.Planks : null, material);
    }

    private static IEnumerable<Coat> Fittings(JsonObject style, Level ground)
    {
        if (style["porch"] is JsonObject porch)
        {
            yield return new Coat([StampParts.PorchPost], null, null, null, ground.Post ?? Course(ground.Wall, Math.Max(1, Number(ground.Wall["extent"], 1)) - 1));
            if (Number(porch["railBlock"], Blocks.OakFence) is > 0 and var rail) yield return new Coat([StampParts.Rail], null, null, null, Solid(rail, 0));
        }
        if (Beams(style) is { } beams) yield return new Coat([StampParts.Beam], null, null, null, Solid(Number(beams["block"], -1), Number(beams["data"], 0)));
        if (DoorOf(Object(style["doorway"])) is { } door) yield return new Coat([StampParts.Door], null, null, null, Solid(door, 0));
        var head = Object((style["doorway"] as JsonObject)?["head"]);
        if ((Word(head, "form") ?? "none") == "none") yield break;
        var (arch, fill) = (Whole(head["block"], Blocks.OakStairs, null), Whole(head["fillBlock"], Blocks.WoodenSlab, head["fillData"]));
        if (Word(Object(style["doorway"]), "door") is null or "air" or "web" && JsonNode.DeepEquals(arch.Material, fill.Material))
        {
            yield return new Coat([StampParts.Door], null, null, null, arch.Material);
            yield break;
        }
        yield return new Coat([StampParts.Door], null, null, BlockGroups.Stairs, arch.Material);
        yield return new Coat([StampParts.Door], null, null, fill.Slab && Word(head, "fill") is null or "upperSlab" ? BlockGroups.Slabs : BlockGroups.Planks, fill.Material);
    }

    private static List<Coat> Seen(List<Coat> coats, JsonObject style)
    {
        var laid = Laid(Object(style["roof"]));
        for (var at = coats.Count - 1; at >= 0; at--)
        {
            var coat = coats[at];
            coat.Parts.RemoveAll(part => Reached(part, laid, coat.Only).All(kind => coats.Skip(at + 1).Any(over => Covers(over, coat, part, kind))));
        }
        for (var at = 0; at < coats.Count; at++)
        {
            var (coat, before) = (coats[at], coats[..at]);
            if (JsonNode.DeepEquals(coat.Material, Solid(Blocks.GlassPane, 0)))
                coat.Parts.RemoveAll(part => part is StampParts.Window or StampParts.GableWindow && !before.Any(under => under.Parts.Contains(part) && IsThin(under.Material)));
            coat.Parts.RemoveAll(part => Reached(part, laid, coat.Only).All(kind =>
                before.FindLast(under => under.Parts.Contains(part) && (under.Only is null || under.Only == kind)) is { } under
                    ? under.From is null && under.To is null && coat.Only is not null && Takes(under.Material, kind) && JsonNode.DeepEquals(under.Material, coat.Material)
                    : JsonNode.DeepEquals(coat.Material, OakOf(part))));
        }
        return [.. coats.Where(coat => coat.Parts.Count > 0)];
    }

    private static bool IsThin(JsonNode material) => Number(material["id"], 0) is var id
        && (id is Blocks.CobblestoneWall or Blocks.IronBars || Blocks.Is(id, Number(material["data"], 0), BlockTag.Pane | BlockTag.Fence));

    private static JsonObject OakOf(string part) => part switch
    {
        StampParts.Post or StampParts.Bay or StampParts.PorchPost or StampParts.Beam => Solid(Blocks.Log, 0),
        StampParts.Rail => Solid(Blocks.OakFence, 0),
        _ => Solid(Blocks.Planks, 0),
    };

    private static IEnumerable<string> Reached(string part, string laid, string? only) =>
        Kinds.Where(kind => only is null || kind == only).Where(kind => part switch
        {
            StampParts.Roof or StampParts.Verge or StampParts.Canopy or StampParts.CanopyVerge => laid switch { "blocks" => kind == BlockGroups.Planks, "slabs" => kind != BlockGroups.Stairs, _ => true },
            StampParts.Door => true,
            _ => kind == BlockGroups.Planks,
        });

    private static bool Covers(Coat over, Coat under, string part, string kind) =>
        over.Parts.Contains(part) && (over.Only is null || over.Only == kind) && (over.From ?? -HighestCourse) <= (under.From ?? -HighestCourse)
        && (over.To ?? HighestCourse) >= (under.To ?? HighestCourse) && Takes(over.Material, kind);

    private static bool Takes(JsonNode material, string kind) =>
        !HoldsAir(material) && (kind == BlockGroups.Planks || (Word(material, "kind") == "solid" && (Number(material["id"], 0), Number(material["data"], 0)) is var (id, data)
            && (kind == BlockGroups.Stairs ? Blocks.StairOf(id, data) is not null : Blocks.SlabOf(id, data) is not null)));

    private static List<Coat> Joined(List<Coat> coats)
    {
        for (var at = 1; at < coats.Count; at++)
        {
            var coat = coats[at];
            var with = coats.FindIndex(before => before.Only == coat.Only && JsonNode.DeepEquals(before.Material, coat.Material) && Meets(before, coat));
            if (with < 0 || with >= at || coats[(with + 1)..at].Any(between => between.Parts.Intersect(coat.Parts).Any())) continue;
            coats[with] = coats[with] with { From = coats[with].From ?? coat.From, Parts = [.. coats[with].Parts.Union(coat.Parts)] };
            coats.RemoveAt(at--);
        }
        return coats;
    }

    private static bool Meets(Coat before, Coat coat) =>
        (before.From, before.To) == (coat.From, coat.To)
        || (before.Parts is [StampParts.Foundation] && coat is { Parts: [StampParts.Floor], From: null, To: null } && before.To is null);

    private static JsonObject Plate(JsonObject style) => Part((style["foundation"] as JsonObject)?["plate"], Solid(Blocks.Planks, 0), 1);

    private static JsonObject Part(JsonNode? stated, JsonObject material, int extent) =>
        stated as JsonObject ?? new JsonObject { ["stack"] = Stack(material), ["extent"] = extent };

    private static JsonObject Stack(JsonObject material) => new() { ["bands"] = new JsonArray(new JsonObject { ["material"] = material, ["thickness"] = 1 }) };

    private static JsonNode Course(JsonObject part, int step)
    {
        var (material, into) = At(part["stack"], step);
        while (material is JsonObject layers && Word(layers, "kind") == "banded" && (Word(layers, "axis") ?? "depth") == "depth")
        {
            var beyond = layers["beyond"];
            (material, into) = At(layers["stack"], into);
            material ??= beyond;
        }
        return material ?? Solid(Blocks.Air, 0);
    }

    private static (JsonNode? Material, int Into) At(JsonNode? stack, int step)
    {
        List<(JsonNode? Material, int Thickness)> bands = [.. (Object(stack)["bands"] as JsonArray ?? []).Select(Object).Select(band => (band["material"], Number(band["thickness"], 1)))];
        var (ending, remaining) = (stack is null ? "hold" : Word(stack, "ending") ?? "hold", Math.Max(0, step));
        if (ending == "cycle" && bands.Sum(band => Math.Max(0, band.Thickness)) is > 0 and var span) remaining %= span;
        foreach (var (material, thickness) in bands)
        {
            if (remaining < thickness) return (material, remaining);
            remaining -= thickness;
        }
        return (bands.Count > 0 && ending == "hold" ? bands[^1].Material : null, remaining);
    }

    private static string Laid(JsonObject roof) => Number(roof["slab"], -1) >= 0 ? "slabs" : Number(roof["stair"], -1) >= 0 ? "stairs" : "blocks";

    private static JsonNode Body(JsonObject roof) => roof["body"] ?? Solid(Blocks.Planks, 1);

    private static JsonNode Verge(JsonObject roof) => roof["verge"] ?? Solid(Blocks.Planks, 5);

    private static JsonObject? Beams(JsonObject style) => style["beams"] is JsonObject beams && Number(beams["block"], -1) >= 0 && Number(beams["reach"], 1) > 0 ? beams : null;

    private static int? DoorOf(JsonObject doorway) => Word(doorway, "door") switch { "spruceDoor" => 193, "darkOakDoor" => 197, _ => null };

    private static bool IsCut(JsonNode material) => Word(material, "kind") != "solid" || Blocks.SlabOf(Number(material["id"], 0), Number(material["data"], 0)) is not null;

    private static (JsonObject Material, bool Slab) Whole(JsonNode? block, int missing, JsonNode? data)
    {
        var (id, kind) = (Number(block, missing), Number(data, 0));
        var whole = Blocks.WholeOf(id, kind);
        return (whole is var (cube, cubeKind) ? Solid(cube, cubeKind) : Solid(id, kind), Blocks.Is(id, BlockTag.Slab));
    }

    private static bool Lays(JsonNode material, int id, int data) => Word(material, "kind") == "solid"
        ? Number(material["id"], 0) == id && Number(material["data"], 0) == data
        : Nested(material).Any(inner => Lays(inner, id, data));

    private static bool IsLog(JsonNode material) => Word(material, "kind") is "laidLog" or "logChecker" || Nested(material).Any(IsLog);

    private static bool HoldsAir(JsonNode material) => IsAir(material) || Nested(material).Any(HoldsAir);

    private static IEnumerable<JsonObject> Nested(JsonNode? node) => node switch
    {
        JsonObject members => members.Select(member => member.Value).SelectMany(Materials),
        _ => [],
    };

    private static IEnumerable<JsonObject> Materials(JsonNode? node) => node switch
    {
        JsonObject held when held.ContainsKey("kind") => [held],
        JsonObject held => held.SelectMany(member => Materials(member.Value)),
        JsonArray list => list.SelectMany(Materials),
        _ => [],
    };

    private static bool IsAir(JsonNode? material) => material is JsonObject && Word(material, "kind") == "solid" && Number(material["id"], 0) == Blocks.Air;

    private static JsonObject Solid(int id, int data) => new() { ["kind"] = "solid", ["id"] = id, ["data"] = data };

    private static JsonObject Object(JsonNode? node) => node as JsonObject ?? [];

    private static bool Holds(JsonNode? node) => node is JsonValue value && value.TryGetValue<bool>(out var holds) && holds;

    private static int Number(JsonNode? node, int missing) =>
        node is JsonValue value && value.GetValueKind() == JsonValueKind.Number
            ? (int)Math.Round(double.Parse(value.ToJsonString(), CultureInfo.InvariantCulture)) : missing;

    private static string? Word(JsonNode? node, string name) =>
        (node as JsonObject)?[name] is JsonValue value && value.TryGetValue<string>(out var word) ? word : null;
}
