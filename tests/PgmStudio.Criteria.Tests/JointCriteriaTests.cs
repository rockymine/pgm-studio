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
    public async Task A_space_without_a_layout_is_not_judged() =>
        await Assert.That(CriteriaCatalogue.Judge(new Space(new WorldProvenance()), JointCriteria.All)).IsEmpty();
}
