using PgmStudio.World;
using PgmStudio.Geom;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Pgm.Tests.Sketch;

/// <summary>The cells a held room stands on are closed to the standing shapes: no mesh, lofted side or other
/// standing shape moves one, on the drawn half or on an image, so the footprint stays as the ordinary shapes
/// laid it, or at the height the room states.</summary>
public sealed class HeldRoomFootprintTests
{
    private const int Plate = 1;

    // Three footprints: over the mesh's peak, across the road and its lofted sides, and over a corner of the mesa.
    private static readonly (string Id, int MinX, int MinZ, int MaxX, int MaxZ)[] Footprints =
    [
        ("on-mesh", 66, 26, 74, 34), ("on-road", 30, -8, 36, -2), ("on-mesa", 8, 38, 16, 46),
    ];

    private static string Rooms(string holds) => string.Concat(Footprints.Select(room =>
        $$"""
        , { "id": "{{room.Id}}", "type": "rectangle", "operation": "add", "role": "woolRoom",
            "min_x": {{room.MinX}}, "min_z": {{room.MinZ}}, "max_x": {{room.MaxX}}, "max_z": {{room.MaxZ}} {{holds}} }
        """));

    // A plate one block thick under a mesh with a peak, a road with lofted sides and a level mesa, and the rooms
    // stated after them.
    private static string Board(string rooms, string mode = "none", string groups = "") => $$"""
    {
      "symmetry": { "mode": "{{mode}}", "centerX": 0, "centerZ": 0 },
      "layers": [{ "id": "ground", "base_y": 0, "layout": {
        "shapes": [
          { "id": "plate", "type": "polygon", "operation": "add", "floor": 0, "height": {{Plate}},
            "vertices": [[4, -60], [100, -60], [100, 60], [4, 60]] },
          { "id": "road", "type": "polyline", "operation": "add", "height_mode": "level", "radius": 1.5, "floor": 0,
            "vertices": [[10, -20], [24, -8], [34, 0], [44, -4], [58, 20]],
            "anchor_heights": [9, 10, 11, 12, 12], "stroke_seed": 11,
            "sides": { "left": { "setback": [4, 6], "rise": [2, 4] }, "right": { "setback": [3, 5], "rise": [1, 3] } } },
          { "id": "mesa", "type": "rectangle", "operation": "add", "height_mode": "level",
            "min_x": 6, "min_z": 30, "max_x": 12, "max_z": 42, "height": 9, "floor": 0 },
          { "id": "land", "type": "polygon", "operation": "add", "floor": 0,
            "vertices": [[4, -60], [100, -60], [100, 60], [4, 60]], "points": [[70.5, 30.5, 20]] }
          {{rooms}}
        ],
        "groups": [{{groups}}]
      } }]
    }
    """;

    private static HashSet<Column> Cells((string Id, int MinX, int MinZ, int MaxX, int MaxZ) room) =>
        [.. from x in Enumerable.Range(room.MinX, room.MaxX - room.MinX)
            from z in Enumerable.Range(room.MinZ, room.MaxZ - room.MinZ)
            select (x, z)];

    private static HashSet<Column> MovedByStanding(string board) =>
        [.. SketchRasterizer.GroundHistory(board).Where(stage => stage.Name.StartsWith("shape:", StringComparison.Ordinal))
            .SelectMany(stage => stage.Courses.Keys)];

    private static Dictionary<Column, int> Tops(string board) =>
        SketchRasterizer.RasterizeColumns(board).GroupBy(run => run.Cell).ToDictionary(runs => runs.Key, runs => runs.Max(run => run.YTop));

    [Test]
    public async Task Without_a_room_the_standing_shapes_move_every_footprint()
    {
        var moved = MovedByStanding(Board(""));

        foreach (var room in Footprints)
            await Assert.That(Cells(room).Count(moved.Contains)).IsGreaterThan(Cells(room).Count / 2);
    }

    [Test]
    [Arguments(""", "relief_scope": "hold" """)]
    [Arguments(""", "height": 7""")]
    public async Task No_standing_shape_moves_a_cell_a_held_room_stands_on(string holds)
    {
        var board = Board(Rooms(holds));
        var moved = MovedByStanding(board);
        var tops = Tops(board);
        var stands = holds.Contains("height", StringComparison.Ordinal) ? 7 : Plate;

        foreach (var room in Footprints)
            foreach (var cell in Cells(room))
            {
                await Assert.That(moved.Contains(cell)).IsFalse();
                await Assert.That(tops[cell]).IsEqualTo(stands);
            }
        // The standing shapes still stand beside the rooms.
        await Assert.That(tops[(7, 32)]).IsEqualTo(9);
        await Assert.That(tops.Count(top => top.Value > Plate + 1)).IsGreaterThan(2000);
    }

    [Test]
    public async Task A_room_that_rides_is_not_closed()
    {
        var moved = MovedByStanding(Board(Rooms("")));

        foreach (var room in Footprints)
            await Assert.That(Cells(room).Any(moved.Contains)).IsTrue();
    }

    [Test]
    [Arguments("rot_180")]
    [Arguments("mirror_x")]
    public async Task The_image_of_a_held_rooms_cell_is_closed_too(string mode)
    {
        var board = Board(Rooms(""", "relief_scope": "hold" """), mode);
        var moved = MovedByStanding(board);
        var tops = Tops(board);
        var axis = FoldModes.Asked(mode).Turns().Single();

        foreach (var room in Footprints)
            foreach (var cell in Cells(room))
            {
                var image = axis.CellAbout(cell.X, cell.Z, 0, 0);
                await Assert.That(moved.Contains(cell) || moved.Contains(image)).IsFalse();
                await Assert.That(tops[image]).IsEqualTo(Plate);
            }
        await Assert.That(tops.Count(top => top.Value > Plate + 1)).IsGreaterThan(4000);
    }

    // The ground in a group that mirrors, the rooms outside it, as a room is drawn into a stored layout.
    private const string Ground = """{ "id": "ground", "mirrors": true, "shapeIds": ["plate", "road", "mesa", "land"] }""";

    [Test]
    [Arguments("mirror_x")]
    [Arguments("rot_180")]
    [Arguments("mirror_z")]
    public async Task A_stated_height_stands_on_every_image_of_the_room(string mode)
    {
        var board = Board(Rooms(", \"height\": 15"), mode, Ground);
        var tops = Tops(board);
        var fold = SketchLayout.Parse(board).Fold();

        foreach (var cell in Footprints.SelectMany(Cells))
            for (var image = 0; image < fold.Order; image++)
                await Assert.That(tops[fold.ImageCell(cell.X, cell.Z, image)]).IsEqualTo(15);
    }

    [Test]
    public async Task A_room_on_an_image_that_states_its_own_height_stands_at_it()
    {
        var other = """, { "id": "other", "type": "rectangle", "operation": "add", "role": "woolRoom", "min_x": -74, "min_z": 26, "max_x": -66, "max_z": 34, "height": 18 }""";
        var tops = Tops(Board(other + Rooms(", \"height\": 15"), "mirror_x", Ground));

        await Assert.That(tops[(70, 30)]).IsEqualTo(15);
        await Assert.That(tops[(-71, 30)]).IsEqualTo(18);
    }
}
