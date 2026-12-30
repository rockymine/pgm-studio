using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Chests;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Lay;

namespace PgmStudio.Build.Tests;

/// <summary>A map's chest loadouts: a role the sketch states holds its own stacks, every other role the seed's,
/// and a role or stack no chest can take is refused.</summary>
public sealed class ChestLoadoutsTests
{
    [Test]
    public async Task A_layout_stating_no_loadouts_holds_the_seeds()
    {
        var loadouts = ChestLoadouts.OfSketch("""{"layers":[]}""");
        foreach (var role in ChestLoadouts.Roles)
            await Assert.That(loadouts.Of(role)).IsEquivalentTo(SeedFolder.Loadout(role));
    }

    [Test]
    public async Task A_stated_role_holds_its_own_stacks_and_the_rest_the_seeds()
    {
        var loadouts = ChestLoadouts.OfSketch("""{"loadouts":{"defense":[{"item":"minecraft:arrow","count":64}]}}""");
        await Assert.That(loadouts.Of(ChestLoadouts.Defense).Single().Item).IsEqualTo("minecraft:arrow");
        await Assert.That(loadouts.Of(ChestLoadouts.WoolUpper)).IsEquivalentTo(SeedFolder.Loadout(ChestLoadouts.WoolUpper));
    }

    [Test]
    public async Task Every_role_has_a_seeded_loadout()
    {
        await Assert.That(SeedFolder.Loadouts.Select(loadout => loadout.Name)).IsEquivalentTo(ChestLoadouts.Roles);
    }

    [Test]
    public async Task An_unknown_role_or_an_unholdable_stack_is_refused()
    {
        await Assert.That(() => ChestLoadouts.OfSketch("""{"loadouts":{"attic":[]}}"""))
            .Throws<DressingParseException>();
        await Assert.That(() => ChestLoadouts.OfSketch("""{"loadouts":{"defense":[{"item":"","count":1}]}}"""))
            .Throws<DressingParseException>();
    }
}
