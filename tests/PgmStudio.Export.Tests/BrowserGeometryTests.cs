using PgmStudio.Build.Reading;
using PgmStudio.Export.Authors;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using PgmStudio.Analysis.Footprint;
using PgmStudio.Build.Brushes;
using PgmStudio.Build.Sketch;
using PgmStudio.Fields.Noise;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Intent;
using PgmStudio.Pgm;

namespace PgmStudio.Export.Tests;

/// <summary>
/// The answers the browser's geometry scripts are held to: <c>tests/fixtures/browser-geometry</c> has one file per
/// script, each case a question and the answer given here. <c>tests/js/browser-geometry.test.js</c> asks the scripts
/// the same. <c>WRITE_BROWSER_GEOMETRY=1</c> writes the answers into the files instead of comparing them.
/// </summary>
public class BrowserGeometryTests
{
    private const double Tolerance = 1e-9;

    private static readonly bool Writes = Environment.GetEnvironmentVariable("WRITE_BROWSER_GEOMETRY") == "1";

    private static readonly JsonSerializerOptions Lines = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static readonly Dictionary<string, Func<JsonObject, JsonNode?>> Answers = new()
    {
        // polygon.js
        ["pointInRing"] = ask => Flags(Points(ask["at"]).Select(at => Polygon.PointInRing(at[0], at[1], Points(ask["ring"])))),
        ["ringSelfIntersects"] = ask => Polygon.SelfIntersects(Points(ask["ring"])),
        ["rasterisePolygon"] = ask => Picture(Inside(ask)),
        ["clipHalfPlane"] = ask => Picture(Shape.Inside(Points(ask["ring"])).Where(cell =>
            new HalfPlane(Number(ask["origin"]![0]), Number(ask["origin"]![1]), (int)ask["normal"]![0]!, (int)ask["normal"]![1]!)
                .HoldsBlock(cell.X, cell.Z))),
        ["polysOverlap"] = ask => ShapeRelation.Of(
            Columns.Of(Shape.Inside(Points(ask["first"]))), Columns.Of(Shape.Inside(Points(ask["second"])))).Joins,

        // simplify.js
        ["douglasPeucker"] = ask => Line(DouglasPeucker.Simplify(Points(ask["points"]), Number(ask["tolerance"]))),
        ["simplifyRing"] = ask => Line(PolygonSimplify.Ring(Points(ask["ring"]), Number(ask["tolerance"]))),

        // transform.js
        ["buildTransform"] = ask => Line(Points(ask["at"]).Select(at => Pair(Box(ask["bbox"]).Onto(Box(ask["drawn"]), at[0], at[1])))),
        ["buildInverseTransform"] = ask => Line(Points(ask["at"]).Select(at => Pair(Box(ask["drawn"]).Onto(Box(ask["bbox"]), at[0], at[1])))),
        ["toScreen"] = ask =>
        {
            double scale = Number(ask["viewport"]!["scale"]), panX = Number(ask["viewport"]!["panX"]), panZ = Number(ask["viewport"]!["panY"]);
            var shown = new Rectangle(panX, panZ, panX + scale, panZ + scale);
            return Line(Points(ask["at"]).Select(at => Pair(new Rectangle(0, 0, 1, 1).Onto(shown, at[0], at[1]))));
        },

        // rasterize.js
        ["rasterizeShapes"] = ask => Picture(SketchRasterizer.Rasterize(Layout(ask["shapes"]!, null, null))),
        ["rasterizeBoard"] = ask => Picture(SketchRasterizer.Rasterize(Layout(ask["shapes"]!, ask["groups"], ask["symmetry"]))),

        // outline-points.js
        ["edgeNear"] = ask =>
        {
            var points = Points(ask["points"]);
            var at = Point(ask["at"]);
            var edges = (bool)ask["closed"]! ? points.Length : points.Length - 1;
            var (away, edge) = Enumerable.Range(0, edges)
                .Select(edge => (Polyline.Nearest([points[edge], points[(edge + 1) % points.Length]], at[0], at[1]).Distance, edge)).Min();
            return away < Number(ask["threshold"]) ? edge : null;
        },
        ["withMidpoint"] = ask => Edited(ask, (layout, at) => SketchGeometryEdit.InsertVertex(layout, "drawn", at, null, null, out _), "edge"),
        ["withoutPoint"] = ask => Edited(ask, (layout, at) => SketchGeometryEdit.RemoveVertex(layout, "drawn", at), "index"),

        // symmetry.js
        ["applySymmetry"] = ask => new JsonArray([.. Images(ask).Select(k => Line(Points(ask["at"]).Select(at => Pair(FoldOf(ask["symmetry"]).Point(at[0], at[1], k)))))]),
        ["applySymmetryToBounds"] = ask => new JsonArray([.. Images(ask).Select(k => Bounds(FoldOf(ask["symmetry"]).Image(Box(ask["bounds"]), k)))]),

        // decompose-cut.js
        ["enclosedVertices"] = ask => new JsonArray([.. Points(ask["ring"]).Index()
            .Where(vertex => Polygon.PointInRing(vertex.Item[0], vertex.Item[1], Points(ask["lasso"]))).Select(vertex => (JsonNode)vertex.Index)]),
        ["polygonArea"] = ask => Rounded(PolygonSimplify.SignedArea(Points(ask["ring"]))),
        ["splitPiece"] = ask => Picture(Inside(ask)),

        // shape.js
        ["toRing"] = ask => Line(ShapeOf(ask["shape"]!).Outline),
        ["containsPoint"] = ask => Flags(Points(ask["at"]).Select(at => ShapeOf(ask["shape"]!).Holds(at[0], at[1]))),
        ["toBounds"] = ask => Bounds(Around(ShapeOf(ask["shape"]!))),
        ["boundsOfShapes"] = ask => Bounds(Rectangle.Around(ask["shapes"]!.AsArray().Select(shape => Around(ShapeOf(shape!))))),
        ["rectToPolygon"] = ask => Line(ShapeOf(ask["shape"]!).Outline),
        ["translateBounds"] = ask => Bounds(Box(ask["bounds"]).Shifted(Number(ask["by"]![0]), Number(ask["by"]![1]))),
        ["translateShape"] = ask => Picture(CoveredBy(ask["shape"]!).Shifted((int)ask["by"]![0]!, (int)ask["by"]![1]!)),
        ["rotateShape"] = ask => Line(ShapeOf(ask["shape"]!).Outline.Select(at =>
            Pair(Turns.Quarters((int)ask["quarters"]!).About(at[0], at[1], Number(ask["pivot"]![0]), Number(ask["pivot"]![1]))))),
        ["scaleShape"] = ask => Line(ShapeOf(ask["shape"]!).Outline.Select(at => Pair(Box(ask["from"]).Onto(Box(ask["to"]), at[0], at[1])))),
        ["snapShape"] = ask => Bounds(Box(ask["shape"]).Rounded()),
        ["splitShape"] = ask => Picture(CoveredBy(ask["shape"]!)),
        // polyline.js
        ["lineLength"] = ask => Rounded(Polyline.Length(Points(ask["points"]))),
        ["nearestOnLine"] = ask => Line(Points(ask["at"]).Select(at => Polyline.Nearest(Points(ask["points"]), at[0], at[1])).Select(hit => Pair((hit.Distance, hit.Arc)))),
        ["distToSegment"] = ask => new JsonArray([.. Points(ask["at"]).Select(at => Rounded(Polyline.Nearest(Points(ask["segment"]), at[0], at[1]).Distance))]),

        // region-convert.js
        ["blockToExtentBounds"] = ask => Bounds(ColumnRect.Around([new Column((int)ask["block"]![0]!, (int)ask["block"]![1]!)])),
        ["drawnBoundsFromBlocks"] = ask => Bounds(ColumnRect.Around(Points(ask["blocks"]).Select(at => new Column((int)at[0], (int)at[1])))),
        ["regionToBounds2d"] = ask => Bounds(Deserializer.RegionFromDict(Dict(ask["region"]!)).Bounds2d!.Value),

        // stroke.js
        ["strokeCenterline"] = ask => Line(Centerline.Of(Points(ask["points"]))),
        ["strokePath"] = ask => Line(PathOf(ask)),
        ["strokeRing"] = ask => Line(StrokeLine.Of(PathOf(ask), Number(ask["radius"]), Edge((string?)ask["style"]), Seed(ask["seed"]), Ends((string?)ask["ends"])).Outline),
        ["valueNoise"] = ask => new JsonArray([.. ask["at"]!.AsArray().Select(at =>
            Rounded(PatternNoise.Value((int)at![0]!, (int)at[1]!, (uint)at[2]!, (int)at[3]!)))]),

        // boolean.js
        ["computeGroups"] = ask => new JsonArray([.. Columns.Of(SketchRasterizer.Rasterize(Layout(ask["shapes"]!, null, null)))
            .Components().OrderBy(group => group.First()).Select(group => Picture(group))]),
        ["computeMirrorPreview"] = ask => new JsonArray([.. Images(ask).Select(k => Line(FoldOf(ask["symmetry"]).ImageRing(Points(ask["ring"]), k)))]),
    };

    // islands.js reads the outline IslandDetector writes, so its question is asked with that outline in it.
    private static JsonNode Islands(JsonObject ask) => JsonNode.Parse(IslandDetector.SerializeJson(
        IslandDetector.Detect(Cells(ask["land"]!), minIslandSize: 1, Neighbours.Four)))!;

    public static IEnumerable<string> Scripts() =>
        Directory.EnumerateFiles(Folder(), "*.json").Select(path => Path.GetFileNameWithoutExtension(path)).Order(StringComparer.Ordinal);

    [Test]
    public async Task The_editor_holds_a_house_to_the_least_span_of_the_studio()
    {
        var script = Path.Combine(Folder(), "..", "..", "..", "src", "PgmStudio.Client", "wwwroot", "js", "studio", "shared", "building.js");
        await Assert.That(File.ReadLines(script)).Contains($"export const MIN_FOOTPRINT_SPAN = {RoomFrames.LeastSpan};");
    }

    [Test]
    [MethodDataSource(nameof(Scripts))]
    public async Task The_fixture_holds_the_answers_given_here(string script)
    {
        var path = Path.Combine(Folder(), script + ".json");
        var cases = JsonNode.Parse(File.ReadAllText(path))!.AsArray().Select(one => one!.AsObject()).ToList();
        await Assert.That(cases.Count).IsGreaterThan(0);

        foreach (var one in cases)
        {
            var (function, ask) = ((string)one["function"]!, one["ask"]!.AsObject());
            JsonNode? answer;
            if (function == "geojsonToSimplified")
            {
                var written = Islands(ask);
                if (Writes) ask["islands"] = written.DeepClone();
                await Assert.That(Same(ask["islands"], written)).IsTrue().Because($"{script}.js: {one["name"]}, the islands");
                answer = ask["land"]!.DeepClone();
            }
            else answer = Answers[function](ask);

            if (Writes) one["answer"] = answer;
            else await Assert.That(Same(one["answer"], answer)).IsTrue()
                .Because($"{script}.js: {one["name"]}: the fixture says {one["answer"]?.ToJsonString()}, C# says {answer?.ToJsonString()}");
        }
        if (Writes) File.WriteAllText(path, Written(cases));
    }

    /// <summary>One case a paragraph, one field a line.</summary>
    private static string Written(List<JsonObject> cases) => "[\n" + string.Join(",\n", cases.Select(one =>
        "  {\n" + string.Join(",\n", one.Select(field => $"    \"{field.Key}\": {field.Value?.ToJsonString(Lines) ?? "null"}")) + "\n  }")) + "\n]\n";

    private static string Folder()
    {
        for (var at = new DirectoryInfo(AppContext.BaseDirectory); at is not null; at = at.Parent)
            if (Path.Combine(at.FullName, "tests", "fixtures", "browser-geometry") is var folder && Directory.Exists(folder)) return folder;
        throw new DirectoryNotFoundException("tests/fixtures/browser-geometry");
    }

    private static bool Same(JsonNode? one, JsonNode? other) => (one, other) switch
    {
        (null, null) => true,
        (JsonArray a, JsonArray b) => a.Count == b.Count && a.Zip(b).All(pair => Same(pair.First, pair.Second)),
        (JsonObject a, JsonObject b) => a.Count == b.Count && a.All(field => b.ContainsKey(field.Key) && Same(field.Value, b[field.Key])),
        (JsonValue a, JsonValue b) when a.GetValueKind() == JsonValueKind.Number && b.GetValueKind() == JsonValueKind.Number =>
            Math.Abs(Number(a) - Number(b)) <= Tolerance,
        (JsonValue a, JsonValue b) => JsonNode.DeepEquals(a, b),
        _ => false,
    };

    // ── what a question states ───────────────────────────────────────────────────
    private static double Number(JsonNode? stated) => double.Parse(stated!.ToJsonString(), System.Globalization.CultureInfo.InvariantCulture);

    private static double[] Point(JsonNode? stated) => [.. stated!.AsArray().Select(Number)];

    private static double[][] Points(JsonNode? stated) => [.. stated!.AsArray().Select(Point)];

    private static uint Seed(JsonNode? stated) => stated is null ? 0 : (uint)stated;

    private static Rectangle Box(JsonNode? stated) =>
        new(Number(stated!["min_x"]), Number(stated["min_z"]), Number(stated["max_x"]), Number(stated["max_z"]));

    private static Fold FoldOf(JsonNode? stated) => stated.Deserialize<Fold>(SketchLayout.Json)!;

    private static IEnumerable<int> Images(JsonObject ask) => Enumerable.Range(1, FoldOf(ask["symmetry"]).Order - 1);

    private static IEnumerable<Column> Inside(JsonObject ask) =>
        Shape.Inside(Points(ask["ring"])).Except((ask["holes"]?.AsArray() ?? []).SelectMany(hole => Shape.Inside(Points(hole))));

    private static List<double[]> PathOf(JsonObject ask) => WanderingLine.Of(
        Points(ask["points"]), ask["wander"] is { } wander ? Number(wander) : 0, (int?)ask["wanderLength"], Seed(ask["seed"]));

    private static StrokeEdge Edge(string? word) =>
        word switch { "rough" => StrokeEdge.Rough, "tapered" => StrokeEdge.Tapered, _ => StrokeEdge.Solid };

    private static LineEnds Ends(string? word) => word == "round" ? LineEnds.Round : LineEnds.Square;

    private static Dictionary<string, object?> Dict(JsonNode stated) => stated.AsObject().ToDictionary(field => field.Key, field => field.Value switch
    {
        JsonObject inner => Dict(inner),
        JsonValue value when value.GetValueKind() == JsonValueKind.Number => Number(value),
        var other => (object?)other?.ToString(),
    });

    private static Columns CoveredBy(JsonNode shape) => SketchRasterizer.CoveredBy(shape.Deserialize<SketchShape>(SketchLayout.Json)!);

    private static Shape ShapeOf(JsonNode stated)
    {
        var shape = stated.Deserialize<SketchShape>(SketchLayout.Json)!;
        return shape.Type switch
        {
            "rectangle" => Shape.Rectangle(shape.MinX!.Value, shape.MinZ!.Value, shape.MaxX!.Value, shape.MaxZ!.Value),
            "circle" => Shape.Circle(shape.CenterX!.Value, shape.CenterZ!.Value, shape.Radius!.Value),
            "polyline" => StrokeLine.Of(Centerline.Of(shape.Vertices!), shape.Radius ?? 0, Edge(shape.StrokeEdge), shape.StrokeSeed ?? 0, Ends(shape.StrokeEnds)),
            "polygon" or "lasso" => Shape.Polygon(shape.Vertices!, shape.Controls is not { Count: > 0 } controls ? null
                : at => controls.GetValueOrDefault(at.ToString()) is { } handles ? (handles.In, handles.Out) : (null, null)),
            _ => Shape.Of(SketchSolids.BodyOf(shape)!),
        };
    }

    private static Rectangle Around(Shape shape) => Rectangle.Around(shape.Outline.Select(at => (at[0], at[1])));

    private static string Layout(JsonNode shapes, JsonNode? groups, JsonNode? symmetry)
    {
        var layout = new JsonObject { ["shapes"] = shapes.DeepClone(), ["groups"] = groups?.DeepClone() ?? new JsonArray() };
        var board = new JsonObject { ["layers"] = new JsonArray(new JsonObject { ["id"] = "ground", ["layout"] = layout }) };
        if (symmetry is not null) board["symmetry"] = symmetry.DeepClone();
        return board.ToJsonString();
    }

    // A closed outline is edited as a polygon and an open one as the route of a stroke.
    private static JsonNode? Edited(JsonObject ask, Func<string, int, GeometryEdit> edit, string at)
    {
        var points = ask["points"]!.DeepClone();
        var layout = (bool)ask["closed"]!
            ? Layout(new JsonArray(new JsonObject { ["id"] = "drawn", ["type"] = "polygon", ["vertices"] = points }), null, null)
            : new JsonObject { ["dressing"] = new JsonObject { ["props"] = new JsonArray(new JsonObject { ["id"] = "drawn", ["kind"] = "stroke", ["points"] = points }) } }.ToJsonString();
        if (edit(layout, (int)ask[at]!).Layout is not { } edited) return null;
        var root = JsonNode.Parse(edited)!;
        return Line(Points((bool)ask["closed"]! ? root["layers"]![0]!["layout"]!["shapes"]![0]!["vertices"] : root["dressing"]!["props"]![0]!["points"]));
    }

    // ── how an answer is written ─────────────────────────────────────────────────
    private static JsonNode Rounded(double value) => JsonValue.Create(Math.Round(value, 12) + 0.0);

    private static double[] Pair((double X, double Z) at) => [at.X, at.Z];

    private static JsonArray Line(IEnumerable<double[]> points) => new([.. points.Select(at => new JsonArray(Rounded(at[0]), Rounded(at[1])))]);

    private static JsonArray Flags(IEnumerable<bool> held) => new([.. held.Select(one => (JsonNode)one)]);

    private static JsonObject Bounds(Rectangle box) => new()
    {
        ["min_x"] = Rounded(box.MinX), ["min_z"] = Rounded(box.MinZ), ["max_x"] = Rounded(box.MaxX), ["max_z"] = Rounded(box.MaxZ),
    };

    // Blocks as text: a row per z from the stated corner, # where a block stands.
    private static JsonObject Picture(IEnumerable<Column> cells)
    {
        var held = Columns.Of(cells);
        var box = held.Bounds;
        return new JsonObject
        {
            ["x"] = box.MinX, ["z"] = box.MinZ,
            ["rows"] = new JsonArray([.. Enumerable.Range(box.MinZ, box.Depth).Select(z =>
                (JsonNode)string.Concat(Enumerable.Range(box.MinX, box.Width).Select(x => held.Contains(x, z) ? '#' : '.')))]),
        };
    }

    private static IEnumerable<Column> Cells(JsonNode picture) => picture["rows"]!.AsArray().Index().SelectMany(row =>
        ((string)row.Item!).Index().Where(cell => cell.Item == '#')
            .Select(cell => new Column((int)picture["x"]! + cell.Index, (int)picture["z"]! + row.Index)));
}
