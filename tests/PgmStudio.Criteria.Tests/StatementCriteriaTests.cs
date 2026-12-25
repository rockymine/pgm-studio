using PgmStudio.Build;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.World;
using PgmStudio.Measures;
using PgmStudio.Intent;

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

        var faults = Failing.Of(new Space(new WorldProvenance(), Standing: Standing.Stated(intent)), StatementCriteria.All);

        await Assert.That(faults.Select(fault => (fault.Criterion, fault.Subject.ToString()))).IsEquivalentTo(
            [(StatementCriteria.ObserverStated, "map"), (StatementCriteria.PointNamed, "point-1"), (StatementCriteria.PointNamed, "point-4")]);
    }

    [Test]
    [Arguments(24, true)]
    [Arguments(31, false)]
    public async Task An_observer_stand_lifted_over_what_is_built_there_fails(int floor, bool atItsHeight)
    {
        var intent = new MapIntent { Observer = new ObserverIntent { Point = new Pt(0, 24, 0) } };
        var record = new WorldProvenance();
        Placer.Place(new VoxelWorld(), record, ObserverRecipe.Build(ObserverRecipe.Default([PgmStudio.Geom.Side.North], "Outback", ["alice"], ["ctw"])),
            new Placement(default, new Height.Absolute(floor)), ObserverRecipe.Piece);

        var faults = Failing.Of(new Space(record, new VoxelWorld(), Standing: new Standing(intent, record)), StatementCriteria.ObserverAtHeight);

        await Assert.That(faults.Count).IsEqualTo(atItsHeight ? 0 : 1);
    }
}
