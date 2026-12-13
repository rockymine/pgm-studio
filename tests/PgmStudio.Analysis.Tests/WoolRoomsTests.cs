using PgmStudio.Analysis.Playability;
using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Analysis.Tests;

/// <summary>A wool room's faces on the void, its complaint of ground on too many sides, and the goal complaints it
/// is judged by as every goal is, buried only outside an enclosure.</summary>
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
        var found = WoolRooms.Check(read, WoolRooms.Faces(18, 18, 22, 22, Void), Nowhere).ToList();
        await Assert.That(found.Select(finding => finding.Rule)).IsEquivalentTo([LayoutRules.WoolRoomOnGround]);
    }

    [Test]
    public async Task A_buried_room_is_a_fault_unless_it_stands_in_an_enclosure()
    {
        var ground = Land(place => true);
        var read = GoalSight.Read(Middle, ground, (_, _, _) => false, (_, _, _) => false, []);
        IEnumerable<Finding> Judged(Dictionary<(int X, int Z), (int Floor, int TopCourse)> enclosures) =>
            GoalSight.Check(read, ground, (_, _, _) => "shape hill", inEnclosure: WoolRooms.InEnclosure(read, enclosures));

        var underHill = Judged(Nowhere).ToList();
        var enclosed = Judged(Enclosure(Floor - 1, Floor + 4)).ToList();
        var floorBelow = Judged(Enclosure(Floor - 20, Floor - 10)).ToList();
        await Assert.That(underHill.Select(finding => finding.Rule)).Contains(ObjectiveRules.GoalBuried);
        await Assert.That(underHill.Single(finding => finding.Rule == ObjectiveRules.GoalBuried).Message).Contains("shape hill");
        await Assert.That(enclosed.Select(finding => finding.Rule)).DoesNotContain(ObjectiveRules.GoalBuried);
        await Assert.That(floorBelow.Select(finding => finding.Rule)).Contains(ObjectiveRules.GoalBuried)
            .Because("an enclosure's floor far under the room does not stand round it");
    }

    [Test]
    public async Task A_room_inside_an_enclosure_raises_no_wool_room_complaint()
    {
        var ground = Land(place => true);
        var read = GoalSight.Read(Middle, ground, (_, _, _) => false, (_, _, _) => false, []);
        var found = WoolRooms.Check(read, WoolRooms.Faces(18, 18, 22, 22, Void), Enclosure(Floor - 1, Floor + 4)).ToList();
        await Assert.That(found).IsEmpty();
    }
}
