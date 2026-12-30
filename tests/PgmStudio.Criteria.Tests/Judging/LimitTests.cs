using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria.Tests;

/// <summary>A value inside its limit lies 0 outside it, and one past an edge lies as many half-widths out.</summary>
public sealed class LimitTests
{
    [Test]
    [Arguments(10.0, 20.0, 15.0, 0.0)]
    [Arguments(10.0, 20.0, 10.0, 0.0)]
    [Arguments(10.0, 20.0, 20.0, 0.0)]
    [Arguments(10.0, 20.0, 5.0, 1.0)]
    [Arguments(10.0, 20.0, 30.0, 2.0)]
    [Arguments(100.0, 120.0, 130.0, 1.0)]
    [Arguments(5.0, 5.0, 6.0, 2.0)]
    [Arguments(5.0, 5.0, 5.0, 0.0)]
    [Arguments(0.0, 0.0, 1.0, 1.0)]
    [Arguments(0.0, 0.0, 2.0, 2.0)]
    public async Task A_value_lies_outside_by_half_widths(double low, double high, double value, double outside)
    {
        await Assert.That(new Limit("walk", low, high, MeasureUnit.Blocks).Outside(value)).IsEqualTo(outside).Within(1e-9);
    }

    [Test]
    public async Task An_open_side_is_never_broken_and_the_other_is_measured_in_tenths_of_its_edge()
    {
        await Assert.That(Limit.Least("walk", 20, MeasureUnit.Blocks).Outside(1000)).IsEqualTo(0);
        await Assert.That(Limit.Least("walk", 20, MeasureUnit.Blocks).Outside(16)).IsEqualTo(2).Within(1e-9);
        await Assert.That(Limit.Most("walk", 20, MeasureUnit.Blocks).Outside(-1000)).IsEqualTo(0);
        await Assert.That(Limit.Most("walk", 20, MeasureUnit.Blocks).Outside(24)).IsEqualTo(2).Within(1e-9);
    }

    [Test]
    public async Task A_limit_says_its_range_in_words()
    {
        await Assert.That(new Limit("walk", 40, 90, MeasureUnit.Blocks).Words).IsEqualTo("40 to 90");
        await Assert.That(Limit.Least("share", 0.25, MeasureUnit.Share).Words).IsEqualTo("at least 0.25");
        await Assert.That(Limit.Most("walk", 2, MeasureUnit.Blocks).Words).IsEqualTo("at most 2");
    }
}
