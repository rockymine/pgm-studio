using PgmStudio.World;
using PgmStudio.Geom;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Pgm.Tests.Sketch;

/// <summary>The cells a held room stands on are closed to the standing shapes: no mesh, lofted side or other
/// standing shape moves one, on the drawn half or on an image, so the footprint stays as the ordinary shapes
/// laid it.</summary>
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
    private static string Board(string rooms, string mode = "none") => $$"""
    {
      "setup": { "mirror_mode": "{{mode}}", "center": { "cx": 0, "cz": 0 } },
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
        "groups": []
      } }]
    }
    """;

    private static HashSet<(int X, int Z)> Cells((string Id, int MinX, int MinZ, int MaxX, int MaxZ) room) =>
        [.. from x in Enumerable.Range(room.MinX, room.MaxX - room.MinX)
            from z in Enumerable.Range(room.MinZ, room.MaxZ - room.MinZ)
            select (x, z)];

    private static HashSet<(int X, int Z)> MovedByStanding(string board) =>
        [.. SketchRasterizer.GroundHistory(board).Where(stage => stage.Name.StartsWith("shape:", StringComparison.Ordinal))
            .SelectMany(stage => stage.Courses.Keys)];

    private static Dictionary<(int X, int Z), int> Tops(string board) =>
        SketchRasterizer.RasterizeColumns(board).ToDictionary(run => run.Cell, run => run.YTop);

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
        var axis = Symmetry.OrbitAxes(mode).Single();

        foreach (var room in Footprints)
            foreach (var cell in Cells(room))
            {
                var image = Symmetry.ApplyCell(cell.X, cell.Z, axis, 0, 0);
                await Assert.That(moved.Contains(cell) || moved.Contains(image)).IsFalse();
                await Assert.That(tops[image]).IsEqualTo(Plate);
            }
        await Assert.That(tops.Count(top => top.Value > Plate + 1)).IsGreaterThan(4000);
    }
}
