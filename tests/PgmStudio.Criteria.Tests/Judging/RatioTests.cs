using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

/// <summary>A criterion over two readings holds the first divided by the second to its limit.</summary>
public sealed class RatioTests
{
    private static Space Stones(int stones, params string[] teams) => new(new WorldProvenance(),
        Standing: Standing.Stated(new MapIntent { Teams = [.. teams.Select(team => new TeamDef { Id = team, Name = team, Color = team })] }),
        Board: [.. Enumerable.Range(1, stones).Select(number => new BoardRegion(BoardRegions.SteppingStone, number, null, Columns.Of(new ColumnRect(number * 5, 0, number * 5 + 2, 2)), []))]);

    private static MeasureAsked Counted(string found) => new(MeasureName.Extent, MeasureWay.Count, MeasureValue.Count, found);

    private static Criterion Rule(double most) => Criterion.Complaint("stonesForEachTeam", CriteriaGroups.Layout, "A map has few stepping stones for each team.",
        Subject.Map, Counted(MeasuredPlaces.Regions), Limit.Most("stones", most, MeasureUnit.Times))
        with { Against = new Other(BoardRegions.SteppingStone, Whose.Shared), Over = new Divisor(Counted(MeasuredPlaces.Teams)) };

    [Test]
    public async Task The_quotient_is_held_to_the_limit_and_said_with_both_readings()
    {
        var failed = Judge.Ask(Stones(3, "red", "blue"), Rule(1)).Single();
        await Assert.That(failed.Met).IsFalse();
        await Assert.That(failed.Measured).IsEqualTo(1.5);
        await Assert.That(failed.Says).IsEqualTo("1.5 times: the teams share 3 of the region stepping stone, over 2 teams, at most 1");

        await Assert.That(Judge.Ask(Stones(3, "red", "blue"), Rule(2)).Single().Met).IsTrue();
    }

    [Test]
    public async Task A_ratio_without_a_divisor_is_not_judged() =>
        await Assert.That(Judge.Ask(Stones(3), Rule(1))).IsEmpty();
}
