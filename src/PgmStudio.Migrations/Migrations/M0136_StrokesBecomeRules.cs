using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentMigrator;
using PgmStudio.Build.Brushes;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every stored <c>stroke</c> of a dressing becomes a paint rule after the stated ones; there is no way back.</summary>
[Migration(136, "Strokes become rules")]
public sealed class M0136_StrokesBecomeRules : Migration
{
    private const double Radius = 3, Coverage = 0.7, StoneGap = 0.3;
    private const uint WornSeed = 11;
    private const int LeastStone = 3;

    private static readonly double[] Tolerances = [3, 2, 1.5, 1, 0.7, 0.5, 0.35, 0.25, 0.15, 0.1, 0.05, 0.02, 0];

    private static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <inheritdoc/>
    public override void Up() => Execute.WithConnection((conn, tx) =>
    {
        var maps = StoredSymmetry.DrawnMaps(conn, tx);
        StoredJson.RewriteMapsWhole(conn, tx, "\"stroke\"", slug => document => Converted(document, maps.GetValueOrDefault(slug)));
    });

    /// <inheritdoc/>
    public override void Down() { }

    /// <summary>The document with its strokes as rules, or null where it has none.</summary>
    /// <param name="document">A layout or a refinement.</param>
    /// <param name="map">The layout of its map with the symmetry stated, or null.</param>
    internal static byte[]? Converted(byte[] document, JsonObject? map)
    {
        JsonNode? root;
        try { root = JsonNode.Parse(Encoding.UTF8.GetString(document)); }
        catch (JsonException) { return null; }
        if (root is not JsonObject layout || layout["dressing"] is not JsonObject dressing || dressing["props"] is not JsonArray props) return null;
        var strokes = props.OfType<JsonObject>().Where(prop => Word(prop, "kind") == "stroke").ToList();
        if (strokes.Count == 0) return null;

        var stated = layout["paint"] as JsonArray ?? [];
        var ground = new Ground(StoredSymmetry.Stating(layout["layers"] is JsonArray ? layout : map ?? layout, map?["symmetry"]));
        var taken = stated.Concat(props).Where(held => Word(held, "kind") != "stroke").Select(held => Word(held, "id")).OfType<string>().ToHashSet(StringComparer.Ordinal);
        var rules = new JsonArray([.. stated.Select(rule => rule?.DeepClone())]);
        foreach (var stroke in strokes) rules.Add(RuleOf(stroke, Untaken(taken, Word(stroke, "id")), DryOf(layout, props, stroke), ground));

        dressing["props"] = new JsonArray([.. props.Where(prop => Word(prop, "kind") != "stroke").Select(prop => prop?.DeepClone())]);
        layout["paint"] = rules;
        return Encoding.UTF8.GetBytes(layout.ToJsonString(Plain));
    }

    private static JsonObject RuleOf(JsonObject stroke, string id, IEnumerable<JsonObject> dry, Ground ground)
    {
        var points = (stroke["points"] as JsonArray ?? []).Select(point => new[] { (double)point![0]!, (double)point[1]! }).ToList();
        var (radius, seed) = ((double?)stroke["radius"] ?? Radius, (uint)((double?)stroke["seed"] ?? 0));
        var style = Word(stroke, "style")?.ToLowerInvariant();
        var round = Word(stroke, "ends") == "round";
        var line = WanderingLine.Of(points, (double?)stroke["wander"] ?? 0, (int?)(double?)stroke["wanderLength"], seed);
        var ends = style == "tapered" ? LineEnds.Tapered : round ? LineEnds.Round : LineEnds.Square;

        Columns Band(IReadOnlyList<double[]> through) => through.Count < 2 || radius <= 0 ? Columns.Empty : Columns.Of(Shape.Line(Centreline.Of(through), radius, ends).Cells());
        Columns band;
        JsonObject outline;
        if (style == "rough" && line.Count > 1 && radius > 0)
        {
            var rough = StrokeLine.Of(line, radius, StrokeEdge.Rough, seed, round ? LineEnds.Round : LineEnds.Square);
            band = Columns.Of(rough.Cells());
            outline = new JsonObject { ["type"] = "polygon", ["vertices"] = Points(AsFew(rough.Outline, PolygonSimplify.Ring, ring => ring.Count < 3 ? Columns.Empty : Columns.Of(Shape.Polygon(ring).Cells()), band)) };
        }
        else
        {
            var wanders = line.Count > 1 && (double?)stroke["wander"] > 0;
            band = wanders ? Columns.Of(Shape.Line(line, radius, ends).Cells()) : Band(points);
            outline = new JsonObject { ["type"] = "polyline", ["vertices"] = Points(wanders ? AsFew(line, PolygonSimplify.Polyline, Band, band) : points), ["radius"] = radius };
            if (ends != LineEnds.Square) outline["ends"] = ends.ToString().ToLowerInvariant();
        }

        var masks = new List<JsonObject>();
        if (style == "worn" && ((double?)stroke["coverage"] ?? Coverage) is < 1 and var share)
            masks.Add(new JsonObject { ["kind"] = "cell", ["seed"] = unchecked(seed + WornSeed), ["cellSize"] = 1, ["jitter"] = 0, ["to"] = share });
        if (style == "stones")
        {
            var size = Math.Max(LeastStone, (int)Math.Round(2 * radius));
            masks.Add(new JsonObject { ["kind"] = "voronoi", ["seed"] = seed, ["cellSize"] = size, ["from"] = Math.Round(size * StoneGap, 2) });
        }
        masks.AddRange(dry);
        masks.AddRange(ground.Under(Word(stroke, "layer"), band));

        var rule = new JsonObject { ["id"] = id };
        if ((bool?)stroke["claimsGround"] == true) rule["label"] = "path";
        rule["material"] = stroke["pave"]?.DeepClone() ?? new JsonObject { ["kind"] = "solid", ["id"] = 13 };
        rule["outline"] = outline;
        if (masks.Count > 0) rule["masks"] = new JsonArray([.. masks]);
        return rule;
    }

    // A basin placed after a stroke filled over it and left its blocks on the bed; every other water kept or took the bed.
    private static IEnumerable<JsonObject> DryOf(JsonObject layout, JsonArray props, JsonObject stroke)
    {
        var fluids = props.OfType<JsonObject>().Where(prop => Word(prop, "kind") == "fluid").ToList();
        var waters = fluids.Concat((layout["modifiers"] as JsonArray ?? []).OfType<JsonObject>().Where(modifier => Word(modifier, "op") is "river" or "coast")).ToList();
        var poured = fluids.Where(fluid => Word(fluid, "shape") == "basin" && props.IndexOf(fluid) > props.IndexOf(stroke)).ToList();
        if (poured.Count == 0) return waters.Count == 0 ? [] : [Dry(null)];
        return waters.Except(poured).Select(water => Word(water, "id")).OfType<string>().Select(Dry);
    }

    private static JsonObject Dry(string? of)
    {
        var mask = new JsonObject { ["kind"] = "blocks", ["groups"] = new JsonArray("water", "lava"), ["side"] = "above", ["not"] = true };
        if (of is not null) mask["of"] = of;
        return mask;
    }

    private static IReadOnlyList<double[]> AsFew(IReadOnlyList<double[]> drawn, Func<IReadOnlyList<double[]>, double, List<double[]>> thinned, Func<IReadOnlyList<double[]>, Columns> cellsOf, Columns wanted)
    {
        IReadOnlyList<double[]> best = drawn;
        var off = int.MaxValue;
        foreach (var tolerance in Tolerances)
        {
            List<double[]> points = [.. thinned(drawn, tolerance).Select(point => new[] { Math.Round(point[0], 2), Math.Round(point[1], 2) })];
            var cells = cellsOf(points);
            var missed = cells.Except(wanted).Count + wanted.Except(cells).Count;
            if (missed < off) (best, off) = (points, missed);
            if (off == 0) break;
        }
        return best;
    }

    private static JsonArray Points(IEnumerable<double[]> points) => new([.. points.Select(point => (JsonNode)new JsonArray(point[0], point[1]))]);

    private static string? Word(JsonNode? holder, string name) =>
        holder is JsonObject held && held[name] is JsonValue value && value.TryGetValue<string>(out var text) && text.Length > 0 ? text : null;

    private static string Untaken(HashSet<string> taken, string? stated)
    {
        var name = stated ?? "path-1";
        for (var number = 2; !taken.Add(name); number++) name = stated is null ? $"path-{number}" : $"{stated}-{number}";
        return name;
    }

    private sealed class Ground
    {
        private readonly JsonObject layout;
        private readonly Lazy<IReadOnlyList<ColumnSegment>> segments;
        private readonly Lazy<Columns> clear;
        private readonly Dictionary<(string Layer, string Id), Columns> cells = [];

        public Ground(JsonObject layout)
        {
            this.layout = layout;
            segments = new(() => Read<IReadOnlyList<ColumnSegment>>(() => SketchRasterizer.RasterizeColumns(layout.ToJsonString()), []));
            clear = new(() => Read(() => Columns.Of(SketchRasterizer.KeepClearCells(layout.ToJsonString())), Columns.Empty));
        }

        public IEnumerable<JsonObject> Under(string? layer, Columns drawn)
        {
            if (drawn.IsEmpty) yield break;
            var layers = (layout["layers"] as JsonArray ?? []).Where(held => Word(held, "id") is not null && Word(held, "thing") is null).ToList();
            var band = drawn.Union(Columns.Of(LayoutText.Symmetry(layout).Copies.SelectMany(image => drawn.Select(cell => (Column)image.ToMap(cell)))));
            var shapes = layers.SelectMany(held => (held!["layout"]?["shapes"] as JsonArray ?? [])
                .Select(shape => (Layer: Word(held, "id")!, Id: Word(shape, "id"), KeepClear: shape?["keepClear"]?.GetValueKind() == JsonValueKind.True)))
                .Where(shape => shape.Id is not null).Select(shape => (shape.Layer, Id: shape.Id!, shape.KeepClear)).ToList();
            var left = new HashSet<string>(StringComparer.Ordinal);
            if (layer is not null && layers.Any(held => Word(held, "id") == layer))
            {
                var (from, to, others) = Beside(layer, shapes.Select(shape => shape.Layer).ToHashSet(StringComparer.Ordinal), band);
                if (to is not null)
                {
                    yield return new JsonObject { ["kind"] = "blocks", ["blocks"] = new JsonArray("air"), ["side"] = "above" };
                    var height = new JsonObject { ["kind"] = "height" };
                    if (from is not null) height["from"] = from;
                    height["to"] = to;
                    yield return height;
                }
                foreach (var shape in shapes)
                    if (shape.Layer != layer && Meets(shape.Layer, shape.Id, others) && left.Add(shape.Id)) yield return NotOf(shape.Id);
                shapes.RemoveAll(shape => shape.Layer != layer);
            }
            if (!clear.Value.Any(band.Contains)) yield break;
            foreach (var shape in shapes)
                if (shape.KeepClear && Meets(shape.Layer, shape.Id, band) && left.Add(shape.Id)) yield return NotOf(shape.Id);
        }

        private (int? From, int? To, Columns Others) Beside(string layer, HashSet<string> plain, Columns band)
        {
            var held = segments.Value.Where(segment => plain.Contains(segment.Layer) && band.Contains(segment.Cell)).ToLookup(segment => segment.Layer == layer);
            var own = held[true].GroupBy(segment => segment.Cell).ToDictionary(column => column.Key, column => column.Max(segment => segment.LastY));
            var alone = Columns.Of(held[false].Where(segment => !own.ContainsKey(segment.Cell)).Select(segment => segment.Cell));
            var crossing = held[false].Where(segment => own.ContainsKey(segment.Cell)).ToLookup(segment => segment.LastY > own[segment.Cell]);
            if (!crossing[true].Any()) return (null, null, alone);
            var floors = segments.Value.Where(segment => plain.Contains(segment.Layer)).Select(segment => (segment.Cell, segment.YFloor)).ToHashSet();
            var under = crossing[false].Where(segment => segment.LastY < own[segment.Cell] && !floors.Contains((segment.Cell, segment.LastY + 1))).Select(segment => segment.LastY + 1).ToList();
            int? from = under.Count > 0 ? Math.Min(own.Values.Min(), under.Max()) : null;
            var to = Math.Max(own.Values.Max(), crossing[true].Min(segment => segment.LastY) - 1);
            return (from, to, Columns.Of(held[false].Where(segment => (from is null || segment.LastY >= from) && segment.LastY <= to).Select(segment => segment.Cell)));
        }

        private bool Meets(string layer, string shape, Columns band)
        {
            if (!cells.TryGetValue((layer, shape), out var covered)) cells[(layer, shape)] = covered = Read(() => CellsOf(layer, shape), Columns.Empty);
            return covered.Any(band.Contains);
        }

        private Columns CellsOf(string layer, string shape)
        {
            var alone = new JsonObject { ["layers"] = new JsonArray([.. (layout["layers"] as JsonArray ?? []).Where(held => Word(held, "id") == layer).Select(held => held!.DeepClone())]) };
            foreach (var name in new[] { "setup", "symmetry" })
                if (layout[name] is { } fold) alone[name] = fold.DeepClone();
            foreach (var held in alone["layers"]!.AsArray())
                if (held!["layout"]?["shapes"] is JsonArray shapes)
                {
                    var only = shapes.Where(entry => Word(entry, "id") == shape).Select(entry => entry!.DeepClone()).ToArray();
                    foreach (var entry in only) entry["keepClear"] = true;
                    held["layout"]!["shapes"] = new JsonArray(only);
                }
            return Columns.Of(SketchRasterizer.KeepClearCells(alone.ToJsonString()));
        }

        private static T Read<T>(Func<T> read, T otherwise)
        {
            try { return read(); }
            catch (Exception fault) when (fault is JsonException or InvalidOperationException or ArgumentException or FormatException) { return otherwise; }
        }

        private static JsonObject NotOf(string id) => new() { ["kind"] = "blocks", ["of"] = id, ["not"] = true };
    }
}
