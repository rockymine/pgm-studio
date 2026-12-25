using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;

namespace PgmStudio.Minecraft.Tests.Movement;

/// <summary>The built fidelity's ground: a world's solid runs and its build zones, read into the places one walk
/// runs over.</summary>
public sealed class BuiltGroundTests
{
    [Test]
    public async Task A_crown_over_the_void_is_void_to_the_walk_and_bridged_where_building_is_allowed()
    {
        // Ground x 0–2 whose top course is 10, then a crown level with it over x 3–5, then ground again x 6–8.
        // Outside every build zone the crown's cells hold nothing and the two fields do not join; inside one
        // they are void a player bridges, one block a cell, rather than ground crossed for nothing.
        var ground = new List<(int X, int Z, int YFloor, int YTopCourse)>();
        var crown = new List<(int X, int Z, int YFloor, int YTopCourse)>();
        for (var x = 0; x < 9; x++)
            if (x is < 3 or > 5) ground.Add((x, 0, 0, 10));
            else crown.Add((x, 0, 7, 10));

        var closed = WalkGround.OfBuilt(ground, crown, []);
        await Assert.That(closed.Ground.Any(place => place.X is >= 3 and <= 5)).IsFalse();
        await Assert.That(Walk.Between(closed.Stand((0, 0))!.Value, closed.Stand((8, 0))!.Value, closed)).IsNull();

        var zoned = WalkGround.OfBuilt(ground, crown, [(3, 0), (4, 0), (5, 0)]);
        var path = Walk.Between(zoned.Stand((0, 0))!.Value, zoned.Stand((8, 0))!.Value, zoned);
        await Assert.That(path).IsNotNull();
        await Assert.That(path!.Cost.Blocks).IsEqualTo(3);
    }

    [Test]
    public async Task A_place_under_a_floating_thing_in_a_cave_is_roofed_by_the_cave_and_in_the_open_by_nothing()
    {
        // Floor to course 2 at x 0 and x 1, a block floating at course 6, a cave roof over x 0 from 17 to 20.
        var walk = WalkGround.OfBuilt([(0, 0, 0, 2), (0, 0, 17, 20), (1, 0, 0, 2)], [(0, 0, 6, 6), (0, 0, 40, 42), (1, 0, 6, 6)], []);
        var piece = CourseSet.Span(6, 6);
        var ground = walk.Uncovered(new Dictionary<Column, CourseSet> { [(0, 0)] = piece.Union(CourseSet.Span(40, 42)), [(1, 0)] = piece });

        await Assert.That(ground.RoofOver(new WalkPlace(0, 0, 3))).IsEqualTo(17);
        await Assert.That(ground.RoofOver(new WalkPlace(0, 0, 21))).IsNull();
        await Assert.That(ground.RoofOver(new WalkPlace(1, 0, 3))).IsNull();
    }
}
