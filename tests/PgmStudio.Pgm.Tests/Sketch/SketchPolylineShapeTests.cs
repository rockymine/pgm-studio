using PgmStudio.Pgm.Sketch;

namespace PgmStudio.Pgm.Tests.Sketch;

/// <summary>
/// The draw-phase path primitive. A path is the one shape stored as something other than its own outline —
/// an open centerline plus a half-width — so the thing under test is that the band those imply reaches every
/// consumer that expects a ring: the footprint, the column, and the mirror image.
/// </summary>
public sealed class SketchPolylineShapeTests
{
    // A straight east-west path across a plate, so the band's width is a column count and not an estimate.
    private static string Layout(double radius, string? edge = null, double baseHeight = 3, bool mirrors = false) => $$"""
    {
      "setup": { "mirror_mode": "mirror_x", "center": { "cx": 40, "cz": 40 } },
      "layers": [{ "id": "ground", "base_y": 0, "layout": {
        "shapes": [
          { "id": "plate", "type": "rectangle", "operation": "add",
            "min_x": 0, "min_z": 0, "max_x": 80, "max_z": 80, "base_height": 2, "floor": 0 },
          { "id": "road", "type": "polyline", "operation": "add",
            "vertices": [[10, 40], [40, 40], [70, 40]],
            "radius": {{radius}}, "base_height": {{baseHeight}}, "floor": 0
            {{(edge is null ? "" : $", \"stroke_edge\": \"{edge}\", \"stroke_seed\": 7")}} }
        ],
        "groups": [ { "id": "i1", "mirrors": {{(mirrors ? "true" : "false")}}, "shapeIds": ["plate", "road"] } ]
      } }]
    }
    """;

    private static Dictionary<(int X, int Z), int> Tops(string layoutJson)
    {
        var tops = new Dictionary<(int X, int Z), int>();
        foreach (var (x, z, _, top, _) in SketchRasterizer.RasterizeColumns(layoutJson))
            if (!tops.TryGetValue((x, z), out var current) || top > current) tops[(x, z)] = top;
        return tops;
    }

    [Test]
    public async Task A_path_covers_the_band_around_its_centerline()
    {
        // The centerline is what was clicked; the footprint is the band. A path that rasterized as its line
        // would be one cell wide, and one that rasterized as nothing would leave the plate showing.
        var tops = Tops(Layout(radius: 3));

        await Assert.That(tops[(40, 40)]).IsEqualTo(3);   // on the line
        await Assert.That(tops[(40, 38)]).IsEqualTo(3);   // inside the band
        await Assert.That(tops[(40, 42)]).IsEqualTo(3);
        await Assert.That(tops[(40, 34)]).IsEqualTo(2);   // past it, the plate
        await Assert.That(tops[(40, 46)]).IsEqualTo(2);
    }

    [Test]
    public async Task The_band_is_as_wide_as_the_radius_says()
    {
        // Twice the radius, to the block: the width is the authored number rather than whatever the smoothing
        // happens to leave.
        var narrow = Tops(Layout(radius: 2));
        var wide   = Tops(Layout(radius: 6));

        var narrowWidth = Enumerable.Range(0, 80).Count(z => narrow.GetValueOrDefault((40, z)) == 3);
        var wideWidth   = Enumerable.Range(0, 80).Count(z => wide.GetValueOrDefault((40, z)) == 3);

        await Assert.That(narrowWidth).IsEqualTo(4);
        await Assert.That(wideWidth).IsEqualTo(12);
    }

    [Test]
    public async Task A_path_carries_its_own_thickness_like_any_other_shape()
    {
        // The band is a footprint like a rectangle's, so the height fields mean on a path what they mean
        // everywhere else — a raised causeway is a path with a thickness, not a new kind of shape.
        var tops = Tops(Layout(radius: 3, baseHeight: 9));

        await Assert.That(tops[(40, 40)]).IsEqualTo(9);
        await Assert.That(tops[(40, 34)]).IsEqualTo(2);
    }

    [Test]
    public async Task A_rough_edge_wanders_the_band_without_losing_it()
    {
        // The two edges that vary a width must still produce a band: a rough path reads a noise field, and a
        // solid one of the same radius is the baseline it wanders around.
        var solid = Tops(Layout(radius: 4));
        var rough = Tops(Layout(radius: 4, edge: "rough"));

        var solidCells = solid.Count(c => c.Value == 3);
        var roughCells = rough.Count(c => c.Value == 3);

        await Assert.That(roughCells).IsGreaterThan(0);
        await Assert.That(roughCells).IsNotEqualTo(solidCells);
    }

    [Test]
    public async Task A_mirrored_path_lands_on_its_own_image()
    {
        // A reflection reverses handedness, so a band re-derived on the far side would swap which edge a
        // varying width was drawn on. Mirroring the band itself is what keeps the two halves the same map.
        var tops = Tops(Layout(radius: 4, edge: "rough", mirrors: true));

        var differing = 0;
        for (var x = 0; x < 80; x++)
            for (var z = 0; z < 80; z++)
            {
                var image = 79 - x;
                if (tops.GetValueOrDefault((x, z)) != tops.GetValueOrDefault((image, z))) differing++;
            }

        await Assert.That(differing).IsEqualTo(0);
    }

    [Test]
    public async Task A_path_of_one_point_is_no_path()
    {
        // A route needs somewhere to go. One click leaves nothing to build a band around, and the plate must
        // come through untouched rather than the rasterizer throwing on it.
        const string Stub = """
        {
          "layers": [{ "id": "ground", "base_y": 0, "layout": {
            "shapes": [
              { "id": "plate", "type": "rectangle", "operation": "add",
                "min_x": 0, "min_z": 0, "max_x": 20, "max_z": 20, "base_height": 2, "floor": 0 },
              { "id": "road", "type": "polyline", "operation": "add",
                "vertices": [[10, 10]], "radius": 3, "base_height": 9, "floor": 0 }
            ],
            "groups": [ { "id": "i1", "mirrors": false, "shapeIds": ["plate", "road"] } ]
          } }]
        }
        """;

        var tops = Tops(Stub);

        await Assert.That(tops.Count).IsEqualTo(400);
        await Assert.That(tops.Values.Distinct().ToList()).IsEquivalentTo(new List<int> { 2 });
    }

    // A road climbing from 10 to 19 over a half-turn board's drawn half, from the centre out and round two
    // bends, standing level on a plate five thick.
    private const string Road = """
        {
          "setup": { "mirror_mode": "rot_180", "center": { "cx": 0, "cz": 0 } },
          "layers": [{ "id": "ground", "base_y": 0, "layout": {
            "shapes": [
              { "id": "plate", "type": "rectangle", "operation": "add", "min_x": -30, "min_z": 0, "max_x": 30, "max_z": 72,
                "base_height": 5, "floor": 0 },
              { "id": "road", "type": "polyline", "operation": "add", "height_mode": "level", "radius": 1.5, "floor": 0,
                "vertices": [[0, 0], [6, 8], [4, 15], [-5, 21], [-10, 29], [-5, 37], [5, 43], [9, 50], [5, 57], [0, 62]],
                "anchor_heights": [11, 11, 12, 13, 14, 15, 16, 17, 18, 19] }
            ],
            "groups": [ { "id": "half", "mirrors": true, "shapeIds": ["plate", "road"] } ]
          } }]
        }
        """;

    /// <summary>A polyline standing level with a height at every point is a road: one band, walked end to end a
    /// course at a time, its top course at each point the height stated there, and the same on the half the
    /// symmetry draws.</summary>
    [Test]
    public async Task A_level_polyline_with_a_height_at_each_point_lays_one_walkable_band_on_both_halves()
    {
        var tops = Tops(Road);
        var band = tops.Where(column => column.Value > 5).ToDictionary(column => column.Key, column => column.Value);
        (int X, int Z)[] around = [(1, 0), (-1, 0), (0, 1), (0, -1)];

        // A point is a corner of four cells, and the road reaches the course the point states in the ones past it.
        int CourseAt(int x, int z) => new[] { (x, z), (x - 1, z), (x, z - 1), (x - 1, z - 1) }.Max(cell => band[cell]) - 1;
        await Assert.That(CourseAt(6, 8)).IsEqualTo(10);
        await Assert.That(CourseAt(-5, 21)).IsEqualTo(12);
        await Assert.That(CourseAt(-10, 29)).IsEqualTo(13);
        await Assert.That(CourseAt(5, 43)).IsEqualTo(15);
        await Assert.That(CourseAt(5, 57)).IsEqualTo(17);

        // One band: every column of it is reached from the centre through columns of it side by side, never
        // climbing or dropping more than a course.
        var reached = new HashSet<(int X, int Z)> { (0, 0) };
        var open = new Queue<(int X, int Z)>(reached);
        while (open.Count > 0)
        {
            var at = open.Dequeue();
            foreach (var (dx, dz) in around)
            {
                var next = (at.X + dx, at.Z + dz);
                if (band.TryGetValue(next, out var top) && Math.Abs(top - band[at]) <= 1 && reached.Add(next)) open.Enqueue(next);
            }
        }
        await Assert.That(band.Count).IsGreaterThan(300);
        await Assert.That(reached.Count).IsEqualTo(band.Count);

        // The top climbs with the line and never falls back along it.
        var along = Enumerable.Range(0, 62).Select(z => band.Where(column => column.Key.Z == z).Max(column => column.Value)).ToList();
        await Assert.That(along.Zip(along.Skip(1)).All(pair => pair.Second >= pair.First - 1)).IsTrue();
        await Assert.That(along[^1] - along[0]).IsGreaterThanOrEqualTo(7);

        // The half the symmetry draws stands at the same heights.
        var apart = band.Count(column => !band.TryGetValue((-column.Key.X - 1, -column.Key.Z - 1), out var image) || image != column.Value);
        await Assert.That(apart).IsEqualTo(0);
    }

    /// <summary>A polyline states a thickness per drawn point and the world builds the ramp it is. A ring
    /// interpolates a height per vertex over a TIN of its own footprint; an open line encloses nothing, so
    /// the reading runs <b>along the arc</b> between the two drawn points bracketing each cell of the band.
    ///
    /// <para>The shape is what is asserted rather than the courses: the top rises from the first anchor to
    /// the middle one and falls back, symmetrically, which is the ramp and is what a uniform
    /// <c>base_height</c> could not be.</para></summary>
    [Test]
    public async Task A_polyline_grades_its_thickness_along_its_own_arc()
    {
        const string Graded = """
        {
          "layers": [{ "id": "ground", "base_y": 0, "layout": { "groups": [], "shapes": [
            { "id": "causeway", "type": "polyline", "operation": "add", "radius": 4, "floor": 0,
              "base_height": 8, "vertices": [[-60, 0], [0, 0], [60, 0]],
              "anchor_heights": [4, 20, 4] } ] } }]
        }
        """;

        var tops = new Dictionary<int, int>();
        foreach (var (x, z, _, top, _) in SketchRasterizer.RasterizeColumns(Graded))
            if (z == 0) tops[x] = Math.Max(tops.GetValueOrDefault(x), top);

        await Assert.That(tops[0]).IsGreaterThan(tops[-30]).Because("the middle anchor states 20");
        await Assert.That(tops[-30]).IsGreaterThan(tops[-58]).Because("the arc grades between the two");
        await Assert.That(tops[0]).IsGreaterThan(tops[30]);
        await Assert.That(tops[30]).IsGreaterThan(tops[58]);
        await Assert.That(tops[-30]).IsEqualTo(tops[30]).Because("the ramp is symmetric about its middle");
        await Assert.That(tops[0] - tops[-58]).IsGreaterThanOrEqualTo(14)
            .Because("the two ends state 4 and the middle states 20");
    }

    /// <summary>A polyline whose statement does not line up with its points builds one thickness the whole
    /// way, which is `SK22`'s subject and is what the reading falls back to.</summary>
    [Test]
    public async Task A_polyline_whose_heights_do_not_line_up_builds_one_thickness()
    {
        const string Mismatched = """
        {
          "layers": [{ "id": "ground", "base_y": 0, "layout": { "groups": [], "shapes": [
            { "id": "causeway", "type": "polyline", "operation": "add", "radius": 4, "floor": 0,
              "base_height": 8, "vertices": [[-60, 0], [0, 0], [60, 0]],
              "anchor_heights": [4, 20] } ] } }]
        }
        """;

        var tops = SketchRasterizer.RasterizeColumns(Mismatched)
            .Where(column => column.Z == 0).Select(column => column.YTop).Distinct().ToList();

        await Assert.That(tops.Count).IsEqualTo(1).Because("every column is the shape's own base_height");
    }
}
