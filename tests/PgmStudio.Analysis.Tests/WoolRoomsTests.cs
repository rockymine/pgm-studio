using PgmStudio.Criteria;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Analysis.Playability;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Analysis.Tests;

/// <summary>The goal complaints a wool room is judged by as every goal is, buried only outside an enclosure.</summary>
public sealed class WoolRoomsTests
{
    private const int Floor = 64;

    private static WalkGround Land(Func<WalkPlace, bool>? roofed = null)
    {
        var places = (from x in Enumerable.Range(0, 41) from z in Enumerable.Range(0, 41)
                      select new WalkPlace(x, z, Floor)).ToHashSet();
        var clear = places.Where(place => roofed?.Invoke(place) == true).ToDictionary(place => place, _ => 3);
        return new WalkGround(places, new HashSet<WalkPlace>(), ColumnRect.Around(places.Select(p => p.Cell).ToHashSet()),
            Clear: clear);
    }

    private static readonly GoalTarget Middle = new("wool room", "red-room", "red", BlockCuboid.FromLast(18, Floor, 18, 22, Floor + 2, 22));

    [Test]
    public async Task A_buried_room_is_a_fault_unless_an_enclosure_roofs_it()
    {
        var ground = Land(place => true);
        var read = GoalSight.Read(Middle, ground, (_, _, _) => false, (_, _, _) => false, []);
        var blocks = read.Goal.Box.Blocks().ToList();
        var underHill = GoalSightCriteria.Faults(read, ground, PgmStudio.Measures.Subject.Region(read.Goal.Name), blocks, causeAt: (_, _, _) => "shape hill").ToList();
        var enclosed = GoalSightCriteria.Faults(read, ground, PgmStudio.Measures.Subject.Region(read.Goal.Name), blocks, skyAsked: false, (_, _, _) => "enclose hall").ToList();
        await Assert.That(underHill.Select(fault => fault.Criterion.Alias)).Contains(ObjectiveRules.GoalBuried);
        await Assert.That(underHill.Single(fault => fault.Criterion.Alias == ObjectiveRules.GoalBuried).Step).IsEqualTo("shape hill");
        await Assert.That(enclosed.Select(fault => fault.Criterion.Alias)).DoesNotContain(ObjectiveRules.GoalBuried);
    }

}
