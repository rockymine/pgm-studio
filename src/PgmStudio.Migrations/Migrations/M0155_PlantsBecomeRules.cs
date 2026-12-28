using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every stored <c>flora</c> prop becomes paint rules that lay its plants into the air; there is no way back.</summary>
[Migration(155, "Plants become rules")]
public sealed class M0155_PlantsBecomeRules : Migration
{
    private const double OnSand = 0.35, InAPatch = 0.7, LeastPatch = 0.15;
    private const int Goal = 4, Crown = 16;

    private static readonly string[] Fertile = ["grass block", "dirt", "coarse dirt", "podzol"];
    private static readonly string[] Dirt = ["dirt", "coarse dirt", "podzol"];
    private static readonly string[] Sand = ["sand", "red sand"];
    private static readonly (int Id, int Data)[] Flowers = [(38, 0), (37, 0), (38, 1), (38, 8)];

    private static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <inheritdoc/>
    public override void Up() => Execute.WithConnection((conn, tx) => StoredJson.RewriteWhole(conn, tx, "\"flora\"", Converted));

    /// <inheritdoc/>
    public override void Down() { }

    /// <summary>The document with one paint rule for each plant of a cover, or null without covers.</summary>
    /// <param name="document">A layout or a refinement.</param>
    internal static byte[]? Converted(byte[] document)
    {
        JsonNode? root;
        try { root = JsonNode.Parse(Encoding.UTF8.GetString(document)); }
        catch (JsonException) { return null; }
        if (root is not JsonObject layout || layout["dressing"] is not JsonObject dressing || dressing["props"] is not JsonArray props) return null;
        var covers = props.OfType<JsonObject>().Where(prop => Word(prop, "kind") == "flora").ToList();
        if (covers.Count == 0) return null;

        var stated = layout["paint"] as JsonArray ?? [];
        var held = props.OfType<JsonObject>().Except(covers).ToList();
        var taken = stated.Concat(held).Select(owner => Word(owner, "id")).OfType<string>().ToHashSet(StringComparer.Ordinal);
        List<JsonObject> off = [Off("tree", "above", Crown)];
        off.AddRange(new[] { "house", "boulder" }.Where(kind => held.Any(prop => Word(prop, "kind") == kind)).Select(kind => Off(kind, "above", Crown)));
        if (stated.Any(rule => Word(rule, "label") == "path")) off.Add(Off("path", "below", 1));

        var rules = new JsonArray([.. stated.Select(rule => rule?.DeepClone())]);
        foreach (var cover in covers.Where(cover => cover["outline"] is JsonObject))
            foreach (var rule in new Cover(cover, off, taken).Rules()) rules.Add(rule);
        dressing["props"] = new JsonArray([.. props.Where(prop => Word(prop, "kind") != "flora").Select(prop => prop?.DeepClone())]);
        layout["paint"] = rules;
        return Encoding.UTF8.GetBytes(layout.ToJsonString(Plain));
    }

    private sealed class Cover(JsonObject prop, List<JsonObject> off, HashSet<string> taken)
    {
        private readonly JsonObject spec = prop["spec"] as JsonObject ?? [];
        private readonly uint seed = (uint)Math.Clamp(Number(prop, "seed") ?? 0, 0, uint.MaxValue);
        private readonly List<JsonObject> laid = [];

        private double Of(string share, double unstated = 0) => Math.Clamp(Number(spec, share) ?? unstated, 0, 1);

        private int Width(string scale, int unstated) => Math.Max(1, (int)(Number(spec, scale) ?? unstated));

        public List<JsonObject> Rules()
        {
            var (fern, tall, bush, cactus) = (Of("fernShare", 0.25), Of("tallShare"), Of("deadBushShare"), Of("cactusShare"));
            var thick = Clumped(Of("coverage", 0.45));
            var (grown, sparse) = (Draw(17, 0, thick), Draw(17, 0, Clumped(Of("coverage", 0.45) * OnSand)));

            Lay("lilies", Of("lilyShare"), Solid(111), ["water"], [.. Patches(55, Of("lilyShare"), Width("scale", 12), 1, thick)]);
            Crops();
            Lay("mushrooms", Of("mushroomShare"), Mixed(52, [(39, 0), (39, 0), (40, 0)]), ["mycelium", "podzol"], [Draw(51, 0, Of("mushroomShare")), grown]);

            var lone = (1 - Math.Pow(1 - cactus, 5)) / 5;
            Lay("cacti", cactus, Solid(81), Sand, [Draw(81, 0, lone * (1 + 2 * lone * thick * OnSand)), sparse, NoStep(), Off("goal", "across", Goal)]);
            for (var course = 1; course < 4; course++)
                Lay($"cacti-{course + 1}", cactus, Solid(81), ["cactus"], [Draw(82, course / 4.0, 1)]);

            string[] clay = ["hardened clay", .. Stained.Select(colour => $"{colour} stained clay")];
            Lay("bushes-on-sand", bush, Solid(32), Sand, [Draw(71, 0, bush), Draw(81, cactus, 1), sparse]);
            Lay("bushes-on-clay", bush, Solid(32), clay, [Draw(71, 0, bush), sparse]);
            Lay("large-ferns", tall * fern, Solid(175, 3), Fertile, [Draw(61, 0, tall), Draw(62, 0, fern), grown, Headroom(), Off("goal", "across", Goal)]);
            Lay("tall-grass", tall, Solid(175, 2), Fertile, [Draw(61, 0, tall), grown, Headroom(), Off("goal", "across", Goal)]);
            if (Reaches(Peaks(Of("flowerShare", 0.18)) * InAPatch * thick)) Lay("flowers", Of("flowerShare", 0.18), Mixed(88, Flowers), Fertile, [.. Patches(33, Of("flowerShare", 0.18), Width("flowerScale", 18), InAPatch, thick)]);
            Lay("bushes", bush, Solid(32), Dirt, [Draw(71, 0, bush), grown]);
            Lay("ferns", fern, Solid(31, 2), Fertile, [Draw(21, 0, fern), grown]);
            Lay("grass", 1, Solid(31, 1), Fertile, [grown]);
            return laid;
        }

        private void Crops()
        {
            var words = (spec["crops"] as JsonArray ?? []).Select(word => word is JsonValue held && held.TryGetValue<string>(out var text) ? text : "").ToList();
            if (words.Count == 0) words.Add("wheat");
            var (width, ripe) = (Width("scale", 12), (int)Math.Round(Of("ripeness", 1) * 7, MidpointRounding.AwayFromZero));
            for (int first = 0, next; first < words.Count; first = next)
            {
                for (next = first + 1; next < words.Count && words[next] == words[first];) next++;
                int? block = words[first] switch { "wheat" => 59, "carrots" => 141, "potatoes" => 142, _ => null };
                if (block is not { } crop) continue;
                var stages = Mixed(93, [.. new[] { ripe - 1, ripe, ripe + 1 }.Select(stage => (crop, Math.Clamp(stage, 0, 7)))], width);
                Lay(words[first], Of("cropShare"), stages, ["farmland"], [Draw(92, (double)first / words.Count, (double)next / words.Count, width), Draw(91, 0, Of("cropShare"))]);
            }
        }

        private void Lay(string plant, double share, JsonObject material, string[] ground, IEnumerable<JsonObject?> masks)
        {
            if (share <= 0) return;
            var below = new JsonObject { ["kind"] = "blocks", ["blocks"] = Words(ground), ["side"] = "below" };
            laid.Add(new JsonObject
            {
                ["id"] = Untaken($"{Word(prop, "id") ?? "cover"}-{plant}"),
                ["material"] = material,
                ["outline"] = Drawn((JsonObject)prop["outline"]!),
                ["masks"] = new JsonArray([new JsonObject { ["kind"] = "blocks", ["blocks"] = Words(["air"]) }, below, .. masks.OfType<JsonObject>().Select(mask => mask.DeepClone()), .. off.Select(mask => mask.DeepClone())]),
            });
        }

        private static JsonNode Drawn(JsonObject outline) =>
            Word(outline, "type") == "point" && (outline["vertices"] as JsonArray)?.FirstOrDefault() is JsonArray { Count: 2 } point
                && point[0] is JsonValue x && point[1] is JsonValue z && x.TryGetValue<double>(out var atX) && z.TryGetValue<double>(out var atZ)
                ? new JsonObject { ["type"] = "rectangle", ["min_x"] = Math.Floor(atX), ["min_z"] = Math.Floor(atZ), ["max_x"] = Math.Floor(atX) + 1, ["max_z"] = Math.Floor(atZ) + 1 }
                : outline.DeepClone();

        private static double Clumped(double share) => share - 0.016 * Math.Min(share, 1 - share);

        private static double Peaks(double share) => share < 0.3 ? 2.5 * Math.Pow(share, 3) : share;

        private bool Reaches(double share)
        {
            var points = (prop["outline"]!["vertices"] as JsonArray ?? []).OfType<JsonArray>()
                .Select(point => point.OfType<JsonValue>().Select(number => number.TryGetValue<double>(out var at) ? at : double.NaN).Where(double.IsFinite).ToList())
                .Where(point => point.Count == 2).ToList();
            if (points.Count < 3) return true;
            double Across(int axis) => points.Max(point => point[axis]) - points.Min(point => point[axis]);
            return Across(0) * Across(1) * share >= 1;
        }

        private IEnumerable<JsonObject?> Patches(uint salt, double share, int width, double inside, double thick)
        {
            if (share < LeastPatch) return [Draw(salt, 0, Peaks(share) * inside), Draw(17, 0, thick)];
            var from = Math.Clamp(0.5 + 1.3 * (0.4886 - share), 0, 1);
            return [new JsonObject { ["kind"] = "noise", ["seed"] = seed + salt, ["scale"] = width, ["octaves"] = 2, ["from"] = Math.Round(from, 3) }, Draw(44, 0, inside), Draw(17, 0, thick)];
        }

        private JsonObject? Draw(uint salt, double from, double to, int width = 1)
        {
            if (from <= 0 && to >= 1) return null;
            var drawn = new JsonObject { ["kind"] = "cell", ["seed"] = seed + salt };
            if (width > 1) (drawn["cellSize"], drawn["jitter"]) = (width, 0);
            if (from > 0) drawn["from"] = Math.Round(from, 4);
            if (to < 1) drawn["to"] = Math.Round(to, 5);
            return drawn;
        }

        private JsonObject Mixed(uint salt, (int Id, int Data)[] blocks, int width = 1) => new()
        {
            ["kind"] = "cell", ["seed"] = seed + salt, ["cellSize"] = width, ["jitter"] = 0, ["warp"] = 0,
            ["palette"] = new JsonArray([.. blocks.Select(block => Solid(block.Id, block.Data))]),
        };

        private string Untaken(string stated)
        {
            var name = stated;
            for (var number = 2; !taken.Add(name); number++) name = $"{stated}-{number}";
            return name;
        }
    }

    private static readonly string[] Stained =
        ["white", "orange", "magenta", "light blue", "yellow", "lime", "pink", "gray", "light gray", "cyan", "purple", "blue", "brown", "green", "red", "black"];

    private static JsonObject Solid(int id, int data = 0) => new() { ["kind"] = "solid", ["id"] = id, ["data"] = data };

    private static JsonObject Off(string of, string side, int within) =>
        new() { ["kind"] = "blocks", ["of"] = of, ["side"] = side, ["within"] = within, ["not"] = true };

    private static JsonObject NoStep() => new() { ["kind"] = "blocks", ["blocks"] = Words(Sand), ["side"] = "beside", ["not"] = true };

    private static JsonObject Headroom() => new() { ["kind"] = "blocks", ["blocks"] = Words(["air"]), ["side"] = "above" };

    private static JsonArray Words(IEnumerable<string> words) => new([.. words.Select(word => (JsonNode)word)]);

    private static double? Number(JsonObject holder, string name) => holder[name] is JsonValue value && value.TryGetValue<double>(out var number) ? number : null;

    private static string? Word(JsonNode? holder, string name) =>
        holder is JsonObject held && held[name] is JsonValue value && value.TryGetValue<string>(out var text) && text.Length > 0 ? text : null;
}
