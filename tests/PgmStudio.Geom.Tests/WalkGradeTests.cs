namespace PgmStudio.Geom.Tests;

/// <summary>The steepest climb along a route, read over a stretch of its run.</summary>
public sealed class WalkGradeTests
{
    private static List<WalkPlace> Route(Func<int, int> height, int length) =>
        [.. Enumerable.Range(0, length + 1).Select(x => new WalkPlace(x, 0, height(x)))];

    [Test]
    public async Task A_staircase_of_single_rises_reads_as_a_cliff()
    {
        // level for 20 blocks, then one block up per block for 14, then level again
        var climb = WalkGrade.Steepest(Route(x => 64 + Math.Clamp(x - 20, 0, 14), 50))!.Value;
        await Assert.That(climb.Degrees).IsEqualTo(45);
        await Assert.That(climb.From.X).IsGreaterThanOrEqualTo(20).And.IsLessThanOrEqualTo(26);
    }

    [Test]
    public async Task A_gentle_ramp_reads_gentle_and_level_ground_does_not_climb()
    {
        var ramp = WalkGrade.Steepest(Route(x => 64 + x / 4, 40))!.Value;
        var level = WalkGrade.Steepest(Route(_ => 64, 40))!.Value;
        await Assert.That(ramp.Degrees).IsLessThanOrEqualTo(15);
        await Assert.That(level.Degrees).IsEqualTo(0);
    }

    [Test]
    public async Task A_descent_is_no_climb_and_a_last_step_up_is_read_over_the_full_span()
    {
        var down = WalkGrade.Steepest(Route(x => 100 - x, 30))!.Value;
        var lastStep = WalkGrade.Steepest(Route(x => x == 30 ? 65 : 64, 30))!.Value;
        await Assert.That(down.Degrees).IsEqualTo(0);
        await Assert.That(lastStep.Degrees).IsEqualTo(7);
    }

    [Test]
    public async Task The_grade_along_a_route_rises_on_the_climb_falls_on_the_descent_and_peaks_at_the_steepest()
    {
        // up one block a block for 10, level for 10, down one a block for 10
        var route = Route(x => 64 + Math.Min(x, 10) - Math.Clamp(x - 20, 0, 10), 30);
        var grades = WalkGrade.Along(route);
        await Assert.That(grades.Length).IsEqualTo(route.Count);
        await Assert.That(grades[0]).IsEqualTo(45);
        await Assert.That(grades[12]).IsEqualTo(0);
        await Assert.That(grades[20]).IsEqualTo(-45);
        await Assert.That(grades.Max()).IsEqualTo(WalkGrade.Steepest(route)!.Value.Degrees);
    }
}
