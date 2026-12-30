using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class GoalPlaceCriteriaTests
{
    private static readonly PieceId Red = new(PieceKinds.Destroyable, "red", 0);

    [Test]
    [Arguments(PieceKinds.Spawn, 2, "goal outside spawns")]
    [Arguments(PieceKinds.WoolRoom, 5, "goal outside wool rooms")]
    [Arguments(PieceKinds.WoolRoom, 6, null)]
    [Arguments(PieceKinds.House, 5, null)]
    public async Task A_monument_over_a_room_even_over_its_open_middle_is_refused_and_one_beside_it_or_over_a_house_is_not(string kind, int x, string? broken)
    {
        var record = new WorldProvenance();
        record.LayRect(0, 0, 20, 20, 0, 9);
        var room = new PieceId(kind, "room", 0);
        record.LayRect(0, 0, 5, 0, 9, 9, room);
        record.LayRect(0, 5, 5, 5, 9, 9, room);
        record.LayRect(x, 2, x + 2, 3, 30, 32, Red, StampParts.Body);
        var standing = new Standing(new MapIntent { Destroyables = [new DestroyableIntent { Owner = "red", Stamp = Red }] }, record);

        var faults = Failing.Of(new Space(record, Standing: standing), GoalPlaceCriteria.All);

        await Assert.That(faults.Select(fault => fault.Criterion.Name)).IsEquivalentTo(broken is null ? [] : new[] { broken });
        await Assert.That(faults.All(fault => fault.Raised() is { Refuses: true, Rule: ObjectiveRules.GoalInARoom })).IsTrue();
    }
}
