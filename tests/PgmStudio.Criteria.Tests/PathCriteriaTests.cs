using PgmStudio.Build.Dressing;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class PathCriteriaTests
{
    private static readonly PieceId Level = new(PieceKinds.Stroke, "level", 0);
    private static readonly PieceId Hillside = new(PieceKinds.Stroke, "hillside", 0);

    [Test]
    public async Task A_path_along_a_hillside_tilts_and_one_stepping_down_a_ledge_is_not_walked()
    {
        var record = new WorldProvenance();
        for (var z = -6; z <= 6; z++) record.ClaimRect(0, z, 19, z, 0, 9 + Math.Max(0, z) * 2);
        record.ClaimRect(0, -6, 9, -6, 10, 11);
        record.ClaimRect(0, -6, 9, -6, 12, 12, Level);
        record.ClaimRect(10, -6, 19, -6, 10, 10, Level);
        record.ClaimRect(0, 0, 19, 0, 10, 10, Hillside);
        var level = new StrokeRoute(Level, true, [.. Enumerable.Range(0, 20).Select(x => (x, -6))]);
        var hillside = new StrokeRoute(Hillside, true, [.. Enumerable.Range(0, 20).Select(x => (x, 0))]);

        var faults = PathCriteria.Judge(record, [level, hillside]);

        await Assert.That(faults.Select(fault => (fault.Criterion, fault.Subject)).Distinct()).IsEquivalentTo(
            [(PathCriteria.PathLevelAcross, Hillside.ToString()), (PathCriteria.PathWalkedAlong, Level.ToString())]);
    }

    [Test]
    public async Task A_path_beside_a_house_passes_and_one_laid_over_its_blocks_fails()
    {
        var beside = new PieceId(PieceKinds.Stroke, "beside", 0);
        var over = new PieceId(PieceKinds.Stroke, "over", 0);
        var house = new PieceId(PieceKinds.House, "mill", 0);
        var record = new WorldProvenance();
        record.ClaimRect(0, 0, 29, 29, 0, 9);
        Step(record, BuildStepKinds.Shapes);
        record.ClaimRect(10, 10, 19, 19, 10, 14, house);
        Step(record, BuildStepKinds.Props);
        record.ClaimRect(0, 9, 9, 9, 10, 10, beside);
        record.ClaimRect(8, 12, 13, 12, 10, 10, over);
        Step(record, BuildStepKinds.Props);
        var routes = new[]
        {
            new StrokeRoute(beside, true, [.. Enumerable.Range(0, 10).Select(x => (x, 9))]),
            new StrokeRoute(over, true, [.. Enumerable.Range(8, 6).Select(x => (x, 12))]),
        };

        var faults = PathCriteria.Judge(record, routes).Where(fault => fault.Criterion == PathCriteria.PathOverNothingBuilt).ToList();

        await Assert.That(faults.Select(fault => fault.Subject)).IsEquivalentTo([over.ToString()]);
        await Assert.That(faults[0].Blocks).IsEquivalentTo([(10, 10, 12), (11, 10, 12), (12, 10, 12), (13, 10, 12)]);
    }

    private static void Step(WorldProvenance record, string kind) =>
        record.AddStep(new BuildStep(kind, kind, new Dictionary<(int X, int Z), PgmStudio.Geom.CourseSet>()));
}
