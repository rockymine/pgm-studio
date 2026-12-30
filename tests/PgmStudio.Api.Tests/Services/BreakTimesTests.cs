using PgmStudio.Api.Services;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Tests;

/// <summary>How long a block of each goal takes with the spawn kit of a map.</summary>
public sealed class BreakTimesTests
{
    private static readonly DestroyableIntent Monument = new() { Id = "monument", Name = "Green Monument", Materials = "emerald block" };

    [Test]
    public async Task A_stated_kit_is_timed_on_the_goals_block_and_on_each_mode_block()
    {
        var intent = new MapIntent
        {
            Destroyables = [Monument],
            Modes = [new ModeIntent("15m", "gold block")],
            Kits = [new KitIntent { Id = SpawnKit.Id, Items = [new KitItemIntent { Material = "stone_pickaxe", Enchantments = [new Enchantment("efficiency")] }] }],
        };

        var lines = BreakTimes.Of(intent, Standing.Stated(intent));

        await Assert.That(lines.Select(line => (line.Material, line.After, line.Seconds, line.Tool))).IsEquivalentTo(
        [
            ("emerald block", (string?)null, (double?)4.2, "stone_pickaxe, efficiency 1"),
            ("gold block", "15m", 2.5, "stone_pickaxe, efficiency 1"),
        ]);
    }

    [Test]
    public async Task The_studios_own_kit_is_timed_where_the_map_states_none()
    {
        var intent = new MapIntent { Destroyables = [Monument], Modes = [] };

        var line = BreakTimes.Of(intent, Standing.Stated(intent)).Single();

        await Assert.That(line.Tool).IsEqualTo("iron pickaxe, efficiency 1");
        await Assert.That(line.Seconds).IsEqualTo(0.95);
    }

    [Test]
    public async Task Two_goals_of_one_name_and_block_stand_once()
    {
        var west = new DestroyableIntent { Name = "West Monument", Materials = "emerald block", Owner = "red" };
        var intent = new MapIntent { Destroyables = [west, west with { Owner = "blue" }], Modes = [] };

        await Assert.That(BreakTimes.Of(intent, Standing.Stated(intent)).Count).IsEqualTo(1);
    }
}
