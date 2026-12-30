using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Observers;
using PgmStudio.Build;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.World;
using PgmStudio.Measures;
using PgmStudio.Geom;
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
        var intent = new MapIntent { Observer = new ObserverIntent { X = 0, Z = 0, Height = new Height.Absolute(24) } };
        var record = new WorldProvenance();
        Placer.Place(new VoxelWorld(), record, ObserverRecipe.Build(ObserverRecipe.Default([PgmStudio.Geom.Side.North], "Outback", ["alice"], ["ctw"])),
            new Placement(default, new Height.Absolute(floor)), ObserverRecipe.Piece);

        var faults = Failing.Of(new Space(record, new VoxelWorld(), Standing: new Standing(intent, record)), StatementCriteria.ObserverAtHeight);

        await Assert.That(faults.Count).IsEqualTo(atItsHeight ? 0 : 1);
    }

    [Test]
    [Arguments(FoldMode.MirrorZ, 40, 0, true)]
    [Arguments(FoldMode.MirrorZ, 40, 2, true)]
    [Arguments(FoldMode.MirrorZ, 40, -3, false)]
    [Arguments(FoldMode.MirrorZ, 0, -53, false)]
    [Arguments(FoldMode.Rot180, -30, 30, true)]
    [Arguments(FoldMode.Rot180, 0, 0, true)]
    [Arguments(FoldMode.Rot180, 0, 30, false)]
    public async Task With_two_teams_the_observer_stands_on_the_line_between_them(FoldMode mode, double x, double z, bool between)
    {
        var (red, blue) = mode == FoldMode.Rot180 ? (new Pt(-50, 10, -50), new Pt(50, 10, 50)) : (new Pt(0, 10, -60), new Pt(0, 10, 60));

        await Assert.That(Placed(mode, [red, blue], new Pt(x, 20, z)).Count).IsEqualTo(between ? 0 : 1);
    }

    [Test]
    [Arguments(40, 40, true)]
    [Arguments(-40, 40, true)]
    [Arguments(0, 0, true)]
    [Arguments(0, 90, false)]
    [Arguments(0, -90, false)]
    public async Task With_four_teams_the_observer_stands_between_two_neighbours(double x, double z, bool between)
    {
        var faults = Placed(FoldMode.Rot90, [new(0, 10, -60), new(60, 10, 0), new(0, 10, 60), new(-60, 10, 0)], new Pt(x, 20, z));

        await Assert.That(faults.Count).IsEqualTo(between ? 0 : 1);
    }

    [Test]
    [Arguments(21, 52.5, true)]
    [Arguments(0, -53, true)]
    [Arguments(30, 30, false)]
    public async Task On_a_turned_map_with_slanted_spawns_the_maps_own_axis_counts_too(double x, double z, bool between)
    {
        var faults = Placed(FoldMode.Rot180, [new(-50, 10, 20), new(50, 10, -20)], new Pt(x, 20, z));

        await Assert.That(faults.Count).IsEqualTo(between ? 0 : 1);
    }

    [Test]
    public async Task An_observer_behind_a_spawn_is_told_the_nearest_place_between_the_teams()
    {
        var faults = Placed(FoldMode.MirrorZ, [new(0, 10, -60), new(0, 10, 60)], new Pt(22, 20, 58));

        await Assert.That(faults.Single().Says!).Contains("(22, 0) is on it");
    }

    private static IReadOnlyList<Judgement> Placed(FoldMode mode, IReadOnlyList<Pt> spawns, Pt observer)
    {
        var intent = new MapIntent
        {
            Symmetry = new Fold(mode),
            Spawns = [.. spawns.Select((point, team) => new SpawnIntent { Id = $"s{team}", Team = $"t{team}", X = point.X, Z = point.Z, Height = new PgmStudio.World.Height.Absolute((int)point.Y) })],
            Observer = new ObserverIntent { X = observer.X, Z = observer.Z, Height = new PgmStudio.World.Height.Absolute((int)observer.Y) },
        };
        var record = new WorldProvenance();
        return Failing.Of(new Space(record, Standing: new Standing(intent, record)), StatementCriteria.ObserverBetweenTeams);
    }
}
