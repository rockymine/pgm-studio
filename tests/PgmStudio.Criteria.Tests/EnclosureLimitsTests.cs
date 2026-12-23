using System.Reflection;
using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria.Tests;

public sealed class EnclosureLimitsTests
{
    [Test]
    public async Task Every_limit_belongs_to_one_role_of_a_layout()
    {
        var stated = typeof(EnclosureLimits).GetFields(BindingFlags.Public | BindingFlags.Static).Select(field => field.GetValue(null)).OfType<Limit>().ToList();

        await Assert.That(EnclosureLimits.ByRole.Values.SelectMany(limits => limits)).IsEquivalentTo(stated);
        await Assert.That(EnclosureLimits.ByRole.Keys.Except(LayoutRoles.All)).IsEmpty();
        await Assert.That(stated.Where(limit => limit.Unit != MeasureUnit.Blocks || limit.Low is null)).IsEmpty();
    }

    [Test]
    public async Task A_limit_of_one_value_is_met_by_that_value_alone()
    {
        var limit = Limit.Exactly("width", 3, MeasureUnit.Blocks);

        await Assert.That((limit.Lowest, limit.Highest, limit.Words)).IsEqualTo((3, 3, "exactly 3"));
        await Assert.That(new[] { 2, 3, 4 }.Where(value => limit.Outside(value) == 0)).IsEquivalentTo([3]);
    }
}
