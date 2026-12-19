using PgmStudio.Geom;
using PgmStudio.Pgm.Authoring;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class StatementCriteriaTests
{
    [Test]
    public async Task A_map_without_an_observer_and_an_unnamed_point_fails_and_points_named_by_side_or_team_pass()
    {
        var intent = new MapIntent
        {
            Teams = [new TeamDef { Id = "red", Name = "Red" }],
            ControlPoints =
            [
                new ControlPointIntent { Id = "point-1" },
                new ControlPointIntent { Id = "point-2", Name = "North Gate" },
                new ControlPointIntent { Id = "point-3", Name = "Red Hill" },
                new ControlPointIntent { Id = "point-4", Name = "Hill 2" },
            ],
        };

        var faults = StatementCriteria.Judge(intent, null);

        await Assert.That(faults.Select(fault => (fault.Criterion, fault.Subject))).IsEquivalentTo(
            [(StatementCriteria.ObserverStated, "map"), (StatementCriteria.PointNamed, "point-1"), (StatementCriteria.PointNamed, "point-4")]);
    }

    [Test]
    public async Task A_spawn_image_stated_a_block_off_its_turned_protection_fails_and_one_turned_through_the_symmetry_passes()
    {
        static SpawnIntent Spawn(int image, PgmRectangle protection) => new()
        {
            Id = $"spawn-{image}", Team = image == 0 ? "red" : "blue", Stamp = new StampId("spawn", "spawn", image), Protection = [protection],
        };
        var red = new PgmRectangle(18, 85, 26, 93);
        var frame = new SymmetryFrame { Mode = "rot_180" };
        var off = new MapIntent { Observer = new ObserverIntent(), Spawns = [Spawn(0, red), Spawn(1, new PgmRectangle(-27, -94, -19, -86))] };
        var turned = off with { Spawns = [Spawn(0, red), Spawn(1, new PgmRectangle(-26, -93, -18, -85))] };

        await Assert.That(StatementCriteria.Judge(off, frame).Select(fault => fault.Criterion)).IsEquivalentTo([StatementCriteria.ImageTurned]);
        await Assert.That(StatementCriteria.Judge(turned, frame)).IsEmpty();
    }
}
