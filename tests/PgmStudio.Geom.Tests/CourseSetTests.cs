namespace PgmStudio.Geom.Tests;

public sealed class CourseSetTests
{
    [Test]
    public async Task A_span_holds_every_course_between_its_ends_and_drops_what_lies_outside_the_column()
    {
        int[] ends = [-5, 0, 1, 62, 63, 64, 65, 127, 128, 191, 192, 254, 255, 300];
        foreach (var floor in ends)
            foreach (var top in ends)
            {
                var stated = Enumerable.Range(0, CourseSet.Height).Where(course => course >= floor && course <= top)
                    .Aggregate(default(CourseSet), (set, course) => set.With(course));
                await Assert.That(CourseSet.Span(floor, top)).IsEqualTo(stated);
            }
    }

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

    [Test]
    public async Task A_set_moves_a_course_up_or_down_across_its_words_and_answers_the_nearest_gap()
    {
        var set = CourseSet.Span(62, 64).With(255).With(0);

        await Assert.That(set.Up().Runs().ToList()).IsEquivalentTo(new[] { (1, 1), (63, 65) }, TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(set.Down().Runs().ToList()).IsEquivalentTo(new[] { (61, 63), (254, 254) }, TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(CourseSet.Span(10, 12).NearestTo(CourseSet.Span(16, 20))).IsEqualTo(4);
        await Assert.That(CourseSet.Span(10, 12).NearestTo(CourseSet.Span(3, 5).With(12))).IsEqualTo(0);
        await Assert.That(CourseSet.Span(10, 12).NearestTo(default)).IsEqualTo(-1);
    }
}
