using System.Text.Json;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Pgm.Tests;

/// <summary>Shared helpers for the board tests: locating the <c>tests/fixtures/boards</c> corpus, loading the
/// checked-in sketches, and normalising a polygon ring so it compares winding- and start-independent.</summary>
internal static class BoardTestSupport
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    /// <summary>Walk up from the test binary to a checked-in path, given relative to the repo root.</summary>
    public static string RepoPath(params string[] parts)
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null)
        {
            var candidate = Path.Combine([dir, .. parts]);
            if (Directory.Exists(candidate) || File.Exists(candidate)) return candidate;
            dir = Directory.GetParent(dir)?.FullName;
        }
        throw new DirectoryNotFoundException($"{Path.Combine(parts)} not found above the test binary");
    }

    /// <summary>The repo's <c>tests/fixtures/boards</c> directory — the checked-in plan/intent/layout fixtures.</summary>
    public static string FixtureDir() => RepoPath("tests", "fixtures", "boards");

    public static string ReadFixture(string file) => File.ReadAllText(Path.Combine(FixtureDir(), file));

    public static MapIntent LoadIntent(string file) =>
        JsonSerializer.Deserialize<MapIntent>(ReadFixture(file), Web)!;

    public static SketchLayout LoadLayout(string file) => SketchLayout.Parse(ReadFixture(file))!;

    /// <summary>The context the terms read a checked-in sketch fixture in: <c>&lt;name&gt;.layout.json</c> and
    /// <c>&lt;name&gt;.intent.json</c>, block by block, with <paramref name="change"/> made to its intent.</summary>
    public static PgmStudio.Build.Composition.Evaluate.EvalContext SketchFixture(string name, PgmStudio.Build.Composition.Evaluate.SeedEnvelopes? envelopes = null,
        Func<MapIntent, MapIntent>? change = null)
    {
        var layoutJson = ReadFixture($"{name}.layout.json");
        var intent = LoadIntent($"{name}.intent.json");
        return SketchMeasures.Context(layoutJson, change is null ? intent : change(intent), SketchLayout.Parse(layoutJson)?.Setup?.Board,
                SketchMeasures.MeasureCell, envelopes)
            ?? throw new InvalidOperationException($"{name} builds no ground");
    }

    /// <summary>The context the terms read a test board in, at <paramref name="cell"/> blocks a cell.</summary>
    public static PgmStudio.Build.Composition.Evaluate.EvalContext SketchContext(PgmStudio.Tests.TestBoard board,
        PgmStudio.Build.Composition.Evaluate.SeedEnvelopes? envelopes = null, int cell = 5)
    {
        var layout = board.Layout();
        return SketchMeasures.Context(layout.ToJson(), board.Intent(), layout.Setup?.Board, cell, envelopes)
            ?? throw new InvalidOperationException("the board builds no ground");
    }

    /// <summary>The context the terms read a composed board's sketch in, at the board's own cell.</summary>
    public static PgmStudio.Build.Composition.Evaluate.EvalContext SketchContext(PgmStudio.Build.Composition.ComposedStages stages,
        PgmStudio.Build.Composition.Evaluate.SeedEnvelopes? envelopes = null)
    {
        var sketch = PgmStudio.Build.Composition.ComposedSketch.Of(stages);
        var layoutJson = JsonSerializer.Serialize(sketch.Layout, SketchLayout.Json);
        return SketchMeasures.Context(layoutJson, sketch.Intent, sketch.Layout.Setup?.Board, stages.Plan.Cell, envelopes)
            ?? throw new InvalidOperationException("the composed board builds no ground");
    }

    /// <summary>Canonicalise a ring (list of <c>[x,z]</c>) to a CCW cycle starting at its smallest vertex, so
    /// two rings describing the same polygon compare equal regardless of start index or winding.</summary>
    public static string NormRing(IReadOnlyList<double[]> ring)
    {
        var pts = ring.Select(v => ((int)Math.Round(v[0]), (int)Math.Round(v[1]))).ToList();
        if (pts.Count == 0) return "";
        double area = 0;
        for (int i = 0, n = pts.Count; i < n; i++)
        {
            var p = pts[i];
            var q = pts[(i + 1) % n];
            area += (double)p.Item1 * q.Item2 - (double)q.Item1 * p.Item2;
        }
        if (area < 0) pts.Reverse();
        var start = pts.IndexOf(pts.Min());
        return string.Join(";", Enumerable.Range(0, pts.Count).Select(i => pts[(start + i) % pts.Count]));
    }

    // Only the terrain shapes are polygon rings; the plan's structural annotations are locked
    // rectangles with no vertices and are compared elsewhere, so the ring helpers skip them.
    private static IEnumerable<SketchShape> TerrainShapes(SketchLayout layout) =>
        (SketchLayout.Stack(layout)[0].Shapes ?? []).Where(s => s.Role is null);

    /// <summary>The normalised ring for every terrain shape in a layout, as a set of strings.</summary>
    public static HashSet<string> ShapeRings(SketchLayout layout) =>
        TerrainShapes(layout).Select(s => NormRing(s.Vertices ?? [])).ToHashSet();

    /// <summary>Map each terrain shape's normalised ring to its base height, for structural comparison.</summary>
    public static Dictionary<string, double> RingHeights(SketchLayout layout) =>
        TerrainShapes(layout).ToDictionary(s => NormRing(s.Vertices ?? []), s => s.Height ?? 0);

    public static (double X, double Y, double Z) T(Pt p) => (Math.Round(p.X), Math.Round(p.Y), Math.Round(p.Z));

    public static (double, double, double, double) R(Rectangle r) => (r.MinX, r.MinZ, r.MaxX, r.MaxZ);
}
