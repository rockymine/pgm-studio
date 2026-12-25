using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentMigrator;
using PgmStudio.Build.Lay;
using PgmStudio.Geom;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every stored <c>lake</c> modifier becomes a <c>crater</c> with a <c>basin</c> or a <c>coast</c> of water at its level.</summary>
[Migration(127, "Lakes become basins")]
public sealed class M0127_LakesBecomeBasins : Migration
{
    private const double LakeDepth = 3, LakeShore = 3, Cut = 12, BedReach = 2, Past = 0.75;

    public override void Up() => Execute.WithConnection((conn, tx) => StoredJson.RewriteWhole(conn, tx, "\"lake\"", Converted));

    public override void Down() { }

    internal static byte[]? Converted(byte[] document)
    {
        JsonNode? root;
        try { root = JsonNode.Parse(Encoding.UTF8.GetString(document)); }
        catch (JsonException) { return null; }
        if (root is not JsonObject layout || layout["modifiers"] is not JsonArray modifiers) return null;
        if (!modifiers.Any(IsLake)) return null;

        var carried = new JsonArray();
        var water = new List<JsonObject>();
        var beds = new List<JsonObject>();
        var fluidsOf = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        for (var at = 0; at < modifiers.Count; at++)
        {
            if (!IsLake(modifiers[at])) { carried.Add(modifiers[at]?.DeepClone()); continue; }
            var lake = (JsonObject)modifiers[at]!;
            var areas = lake["mask"]?["areas"] as JsonArray ?? [];
            for (var nth = 0; nth < areas.Count; nth++)
            {
                if (areas[nth] is not JsonObject area || Outline.Of(area) is not { } outline) continue;
                var suffix = nth == 0 ? "" : $"-{nth + 1}";
                var id = (string?)lake["id"] ?? $"lake-{at}";
                if (LevelOf(layout, carried, lake, area) is not { } level) continue;
                var depth = (double?)lake["depth"] ?? LakeDepth;

                var reach = outline.Reach;
                var crater = new JsonObject
                {
                    ["id"] = id + suffix, ["op"] = "crater", ["floor"] = level - depth,
                    ["flat"] = reach - depth + 0.5, ["slope"] = 1, ["mask"] = MaskOf(lake, outline.Scaled((reach + Cut) / reach)),
                };
                foreach (var kept in (string[])["name", "off", "soft", "mode", "leaves"])
                    if (lake[kept] is { } value) crater[kept] = value.DeepClone();
                carried.Add(crater);
                if ((bool?)lake["off"] == true) continue;

                var fluid = $"{id}{suffix}-water";
                if (!fluidsOf.TryGetValue(id, out var filled)) fluidsOf[id] = filled = [];
                filled.Add(fluid);

                if ((bool?)lake["mask"]?["mirror"] == true && !modifiers.Any(river => Meets(river, outline)))
                {
                    water.Add(new JsonObject
                    {
                        ["kind"] = "fluid", ["id"] = fluid, ["shape"] = "basin", ["fluid"] = "water", ["level"] = level - 1,
                        ["shore"] = 0, ["edge"] = 0, ["points"] = outline.Scaled((reach + Past) / reach).Points(),
                    });
                    if (lake["bed_material"] is { } bed)
                        beds.Add(new JsonObject
                        {
                            ["id"] = $"{fluid}-bed", ["material"] = bed.DeepClone(),
                            ["near"] = new JsonObject { ["fluid"] = fluid, ["width"] = BedReach },
                        });
                    continue;
                }

                var coast = new JsonObject
                {
                    ["id"] = fluid, ["op"] = "coast", ["level"] = level, ["depth"] = depth,
                    ["shelf"] = Math.Max((double?)lake["shore"] ?? LakeShore, 1), ["mask"] = MaskOf(lake, outline),
                };
                if (lake["bed_material"] is { } floor) coast["bed_material"] = floor.DeepClone();
                carried.Add(coast);
            }
        }

        layout["modifiers"] = carried;
        if (water.Count > 0)
        {
            if (layout["dressing"] is not JsonObject dressing) layout["dressing"] = dressing = new JsonObject();
            if (dressing["props"] is not JsonArray props) dressing["props"] = props = [];
            foreach (var basin in water) props.Add(basin);
        }
        var rules = (layout["paint"] as JsonArray ?? []).SelectMany(rule => Retargeted(rule, fluidsOf)).ToList();
        if (beds.Count + rules.Count > 0) layout["paint"] = new JsonArray([.. beds, .. rules]);
        return Encoding.UTF8.GetBytes(layout.ToJsonString());
    }

    private static IEnumerable<JsonNode?> Retargeted(JsonNode? rule, IReadOnlyDictionary<string, List<string>> fluidsOf)
    {
        if (rule?["near"]?["modifier"] is not { } held || !fluidsOf.TryGetValue((string)held!, out var fluids))
            return [rule?.DeepClone()];
        return fluids.Select((fluid, nth) =>
        {
            var copy = (JsonObject)rule.DeepClone();
            var near = (JsonObject)copy["near"]!;
            near.Remove("modifier");
            near["fluid"] = fluid;
            if (nth > 0) copy["id"] = $"{(string?)copy["id"]}-{nth + 1}";
            return (JsonNode?)copy;
        });
    }

    private static bool IsLake(JsonNode? modifier) => modifier is JsonObject held && (string?)held["op"] == "lake";

    private static bool Meets(JsonNode? modifier, Outline outline)
    {
        if (modifier is not JsonObject river || (string?)river["op"] != "river" || (bool?)river["off"] == true) return false;
        return (river["mask"]?["areas"] as JsonArray ?? []).Any(area =>
        {
            if (area?["points"] is not JsonArray { Count: >= 2 } points) return false;
            var line = points.Select(point => new[] { (double)point![0]!, (double)point[1]! }).ToList();
            var half = ((double?)area["width"] ?? 0) / 2;
            return outline.Ring().Any(corner => Polyline.Nearest(line, corner[0], corner[1]).Distance <= half)
                || line.Any(point => Polygon.Contains([.. outline.Ring(), outline.Ring()[0]], point[0], point[1]));
        });
    }

    private static JsonObject MaskOf(JsonObject lake, Outline outline)
    {
        var mask = new JsonObject { ["areas"] = new JsonArray(outline.Area()) };
        if (lake["mask"]?["mirror"] is { } mirror) mask["mirror"] = mirror.DeepClone();
        return mask;
    }

    private static double? LevelOf(JsonObject layout, JsonArray before, JsonObject lake, JsonObject area)
    {
        if ((double?)lake["level"] is { } stated) return Math.Floor(stated);
        const string probe = "lake-probe";
        var shore = (double?)lake["shore"] ?? LakeShore;
        var mask = new JsonObject { ["areas"] = new JsonArray(area.DeepClone()) };
        if (lake["mask"]?["mirror"] is { } mirror) mask["mirror"] = mirror.DeepClone();
        var copy = (JsonObject)layout.DeepClone();
        var stack = (JsonArray)before.DeepClone();
        stack.Add(new JsonObject { ["id"] = probe, ["op"] = "coast", ["shelf"] = Math.Max(shore, 1), ["mask"] = mask });
        copy["modifiers"] = stack;
        var made = SketchRasterizer.WaterOf(copy.ToJsonString()).Values.Where(wet => wet.Body == probe).ToList();
        return made.Count == 0 ? null : made.Min(wet => wet.Surface);
    }

    private sealed record Outline(double[] Centre, double[] Radii, double Angle, double[][]? Corners)
    {
        public double Reach => Corners is null ? Math.Max(Radii[0], Radii[1])
            : Corners.Max(point => Math.Sqrt(Squared(point[0] - Centre[0]) + Squared(point[1] - Centre[1])));

        public static Outline? Of(JsonObject area)
        {
            if ((string?)area["kind"] is "polygon" && area["points"] is JsonArray { Count: >= 3 } points)
            {
                var corners = points.Select(point => new[] { (double)point![0]!, (double)point[1]! }).ToArray();
                return new Outline([corners.Average(point => point[0]), corners.Average(point => point[1])], [0, 0], 0, corners);
            }
            return (string?)area["kind"] is null or "ellipse" && area["at"] is JsonArray at
                ? new Outline([(double)at[0]!, (double)at[1]!], [(double?)area["rx"] ?? 0, (double?)area["rz"] ?? 0],
                              (double?)area["angle"] ?? 0, null)
                : null;
        }

        public Outline Scaled(double by) => Corners is null
            ? this with { Radii = [Radii[0] * by, Radii[1] * by] }
            : this with
            {
                Corners = [.. Corners.Select(point => new[] { Centre[0] + (point[0] - Centre[0]) * by, Centre[1] + (point[1] - Centre[1]) * by })],
            };

        public JsonObject Area() => Corners is null
            ? new JsonObject
            {
                ["kind"] = "ellipse", ["at"] = Pair(Centre), ["rx"] = Radii[0], ["rz"] = Radii[1], ["angle"] = Angle,
            }
            : new JsonObject { ["kind"] = "polygon", ["points"] = Points() };

        public JsonArray Points() => new([.. Ring().Select(point => (JsonNode)Pair(point))]);

        public double[][] Ring() => Corners ??
            [.. Shape.Ellipse(Centre[0], Centre[1], Radii[0], Radii[1], Angle).Outline
                .Select(point => new[] { Math.Round(point[0], 2), Math.Round(point[1], 2) })];

        private static JsonArray Pair(double[] point) => new(point[0], point[1]);

        private static double Squared(double value) => value * value;
    }
}
