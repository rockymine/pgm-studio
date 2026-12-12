using PgmStudio.Analysis.Playability;
using PgmStudio.Domain;
using PgmStudio.Geom;

namespace PgmStudio.Analysis.Tests;

/// <summary>A wool room's faces on the void, and the two complaints of a room: ground on too many sides, and
/// buried outside an enclosure.</summary>
public sealed class WoolRoomsTests
{
    private const int Floor = 64;

    // Land spans x 0..40, z 0..40; the room stands at x 30..36, z 30..36.
    private static bool Void(int x, int z) => x is < 0 or > 40 || z is < 0 or > 40;

    [Test]
    public async Task A_room_two_blocks_from_two_edges_is_a_corner()
    {
        var faces = WoolRooms.Faces(36, 36, 38, 38, Void);
        await Assert.That(faces.Where(face => face.OnVoid).Select(face => face.Side)).IsEquivalentTo(["east", "south"]);
    }

    [Test]
    public async Task A_room_in_the_middle_of_the_land_has_no_face_on_the_void()
    {
        var faces = WoolRooms.Faces(18, 18, 22, 22, Void);
        await Assert.That(faces.Any(face => face.OnVoid)).IsFalse();
    }

    private static WalkGround Land(Func<WalkPlace, bool>? roofed = null)
    {
        var places = (from x in Enumerable.Range(0, 41) from z in Enumerable.Range(0, 41)
                      select new WalkPlace(x, z, Floor)).ToHashSet();
        var clear = places.Where(place => roofed?.Invoke(place) == true).ToDictionary(place => place, _ => 3);
        return new WalkGround(places, new HashSet<WalkPlace>(), Cells.BoundingBox(places.Select(p => p.Cell).ToHashSet()),
            Clear: clear);
    }

    private static readonly GoalTarget Middle = new("wool room", "red-room", "red", new BlockBox(18, Floor, 18, 22, Floor + 2, 22));

    private static readonly Dictionary<(int X, int Z), (int Floor, int TopCourse)> Nowhere = [];

    /// <summary>An enclosure whose courses at one column of the room's footprint run from
    /// <paramref name="floor"/> to <paramref name="top"/>.</summary>
    private static Dictionary<(int X, int Z), (int Floor, int TopCourse)> Enclosure(int floor, int top) =>
        new() { [(20, 20)] = (floor, top) };

    [Test]
    public async Task A_room_on_open_ground_raises_ground_on_too_many_sides()
    {
        var ground = Land();
        var read = GoalSight.Read(Middle, ground, (_, _, _) => false, (_, _, _) => false, []);
        var found = WoolRooms.Check(read, WoolRooms.Faces(18, 18, 22, 22, Void), ground, (_, _, _) => null, Nowhere).ToList();
        await Assert.That(found.Select(finding => finding.Rule)).IsEquivalentTo([LayoutRules.WoolRoomOnGround]);
    }

    [Test]
    public async Task A_buried_room_is_a_fault_unless_it_stands_in_an_enclosure()
    {
        var ground = Land(place => true);
        var read = GoalSight.Read(Middle, ground, (_, _, _) => false, (_, _, _) => false, []);
        var faces = WoolRooms.Faces(36, 36, 38, 38, Void);

        var underHill = WoolRooms.Check(read, faces, ground, (_, _, _) => "shape hill", Nowhere).ToList();
        var enclosed = WoolRooms.Check(read, faces, ground, (_, _, _) => "shape hill", Enclosure(Floor - 1, Floor + 4)).ToList();
        var floorBelow = WoolRooms.Check(read, faces, ground, (_, _, _) => "shape hill", Enclosure(Floor - 20, Floor - 10)).ToList();
        await Assert.That(underHill.Select(finding => finding.Rule)).Contains(LayoutRules.WoolRoomBuried);
        await Assert.That(underHill.Single(finding => finding.Rule == LayoutRules.WoolRoomBuried).Message).Contains("shape hill");
        await Assert.That(enclosed.Select(finding => finding.Rule)).DoesNotContain(LayoutRules.WoolRoomBuried);
        await Assert.That(floorBelow.Select(finding => finding.Rule)).Contains(LayoutRules.WoolRoomBuried)
            .Because("an enclosure's floor far under the room does not stand round it");
    }

    [Test]
    public async Task A_room_inside_an_enclosure_raises_neither_complaint_whatever_step_roofs_it()
    {
        var ground = Land(place => true);
        var read = GoalSight.Read(Middle, ground, (_, _, _) => false, (_, _, _) => false, []);
        var found = WoolRooms.Check(read, WoolRooms.Faces(18, 18, 22, 22, Void), ground,
            (_, _, _) => "structures", Enclosure(Floor - 1, Floor + 4)).ToList();
        await Assert.That(found).IsEmpty();
    }
}
