using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class JointCriteriaTests
{
    private static readonly StatedRect Hall = Wing(0, 5, 10, 5, alongX: true);

    private static StatedRect Wing(int minX, int minZ, int width, int depth, bool alongX) =>
        new(LayoutRoles.Wing, ColumnRect.FromSize(minX, minZ, width, depth), alongX);

    private static Space Laid(params StatedRect[] rects) => new(new WorldProvenance(), Layout: new StatedLayout(rects));

    private static async Task Fails(Criterion criterion, double measured, StatedRect wing)
    {
        var judgement = Failing.Of(Laid(Hall, wing), JointCriteria.All).Single();
        await Assert.That((judgement.Criterion, judgement.Measured)).IsEqualTo((criterion, measured));
    }

    [Test]
    public async Task Wings_fail_by_the_columns_they_share() =>
        await Fails(JointCriteria.WingsShareNoBlock, 10, Wing(2, 1, 5, 6, alongX: false));

    [Test]
    public async Task Wings_fail_by_the_share_of_the_shorter_side_they_touch_over() =>
        await Fails(JointCriteria.WingsShareAWholeSide, 0.75, Wing(7, 1, 4, 4, alongX: false));

    [Test]
    public async Task Two_ridges_along_the_shared_side_fail_and_so_do_none()
    {
        await Fails(JointCriteria.RidgesNotSideBySide, 2, Wing(0, 0, 10, 5, alongX: true));
        await Fails(JointCriteria.RidgesNotEndToEnd, 0, Wing(10, 5, 5, 5, alongX: true));
    }

    [Test]
    [Arguments(4, 0.8, true)]
    [Arguments(5, 1.0, true)]
    [Arguments(6, 1.2, false)]
    public async Task A_wing_is_held_to_the_depth_of_its_hall(int width, double measured, bool met)
    {
        var wing = Wing(0, 0, width, 5, alongX: false);
        foreach (var laid in new[] { Laid(Hall, wing), Laid(wing, Hall) })
        {
            var failed = Failing.Of(laid, JointCriteria.WingNoLongerThanItsHall);
            await Assert.That(failed.Count == 0).IsEqualTo(met);
            if (!met) await Assert.That(failed.Single().Measured).IsEqualTo(measured);
        }
    }

    [Test]
    public async Task One_wing_may_be_the_hall_of_another_and_have_a_hall_itself()
    {
        var middle = Wing(2, 0, 5, 5, alongX: false);
        var outer = Wing(7, 1, 4, 3, alongX: true);

        var judged = CriteriaCatalogue.Judge(Laid(Hall, middle, outer), JointCriteria.All);

        await Assert.That(judged.All(judgement => judgement.Met)).IsTrue();
        await Assert.That(judged.Where(judgement => judgement.Criterion == JointCriteria.WingNoLongerThanItsHall).Select(judgement => judgement.Subject.Number))
            .IsEquivalentTo([(int?)1, 2]);
    }

    [Test]
    public async Task A_space_without_a_layout_is_not_judged() =>
        await Assert.That(CriteriaCatalogue.Judge(new Space(new WorldProvenance()), JointCriteria.All)).IsEmpty();
}
