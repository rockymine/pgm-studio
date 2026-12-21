using PgmStudio.Build.Stamping;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class GoalSightCriteriaTests
{
    private const int Side = 20;

    private static readonly StampId Monument = new(ThingKinds.Destroyable, "monument", 0);
    private static readonly StampId House = new(ThingKinds.House, "hut", 0);

    private static IReadOnlyList<Criterion> Judge(bool housed)
    {
        var record = new WorldProvenance();
        record.ClaimRect(0, 0, Side, Side, 0, 9);
        static bool Wall((int X, int Z) cell) =>
            cell.X is 6 or 14 && cell.Z is >= 6 and <= 14 || cell.Z is 6 or 14 && cell.X is >= 6 and <= 14;
        static bool Inside((int X, int Z) cell) => cell.X is > 6 and < 14 && cell.Z is > 6 and < 14;
        var places = new HashSet<WalkPlace>();
        var clear = new Dictionary<WalkPlace, int>();
        for (var x = 0; x <= Side; x++)
            for (var z = 0; z <= Side; z++)
            {
                if (housed && Wall((x, z))) continue;
                var place = new WalkPlace(x, z, 10);
                places.Add(place);
                if (housed && Inside((x, z))) clear[place] = 8;
            }
        if (housed)
        {
            var walls = Enumerable.Range(6, 9).SelectMany(x => Enumerable.Range(6, 9).Select(z => (x, z))).Where(Wall).ToList();
            var roof = Enumerable.Range(7, 7).SelectMany(x => Enumerable.Range(7, 7).Select(z => (x, z))).ToList();
            record.Claim(walls, RecordFixtures.Courses(walls, 10, 18), House, HouseRecipe.HousePart);
            record.Claim(roof, RecordFixtures.Courses(roof, 18, 18), House, HouseRecipe.HousePart);
        }
        record.Claim([(10, 10)], RecordFixtures.Courses([(10, 10)], 14, 16), Monument, ObjectiveStamper.BodyPart);
        var ground = new WalkGround(places, new HashSet<WalkPlace>(), PgmStudio.Geom.ColumnRect.FromSize(0, 0, Side + 1, Side + 1), Clear: clear);
        var intent = new MapIntent { Destroyables = [new DestroyableIntent { Owner = "red", Stamp = Monument }] };
        return [.. GoalSightCriteria.Judge(new VoxelWorld(), record, intent, ground).Select(fault => fault.Criterion)];
    }

    [Test]
    public async Task A_monument_inside_a_house_is_under_a_thing_and_far_from_open_sky()
    {
        var faults = Judge(housed: true);

        await Assert.That(faults).Contains(GoalSightCriteria.GoalUnderNoThing);
        await Assert.That(faults).Contains(GoalSightCriteria.GoalNearOpenSky);
    }

    [Test]
    public async Task A_monument_in_the_open_is_neither()
    {
        var faults = Judge(housed: false);

        await Assert.That(faults).DoesNotContain(GoalSightCriteria.GoalUnderNoThing);
        await Assert.That(faults).DoesNotContain(GoalSightCriteria.GoalNearOpenSky);
    }
}
