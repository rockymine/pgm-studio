namespace PgmStudio.Geom.Tests;

public sealed class CourseSetTests
{
    [Test]
    public async Task A_set_with_a_gap_answers_its_runs_and_its_hull()
    {
        var set = CourseSet.Span(3, 5).With(9).With(255);

        await Assert.That(set.Runs().ToList()).IsEquivalentTo(new[] { (3, 5), (9, 9), (255, 255) },
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That((set.Lowest, set.Highest, set.Count)).IsEqualTo((3, 255, 5));
        await Assert.That(set.IsRun).IsFalse();
        await Assert.That(set.Contains(7)).IsFalse();
        await Assert.That(set.Contains(9)).IsTrue();
    }

    [Test]
    public async Task Two_sets_with_the_same_courses_are_equal()
    {
        await Assert.That(CourseSet.Span(60, 70)).IsEqualTo(CourseSet.Span(60, 64).Union(CourseSet.Span(65, 70)));
        await Assert.That(CourseSet.Span(60, 70).IsRun).IsTrue();
        await Assert.That(default(CourseSet).Lowest).IsEqualTo(-1);
    }
}
