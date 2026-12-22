using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Minecraft.Tests;

/// <summary>
/// PGM material matches → block ids (<see cref="Blocks"/>), and what a name no block has answers.
/// </summary>
public sealed class BlockMaterialTests
{
    [Test]
    public async Task A_plain_name_resolves()
        => await Assert.That(Blocks.Matching("stained glass")).IsEquivalentTo(new[] { 95 });

    [Test]
    public async Task Separators_and_case_do_not_matter()
    {
        // PGM's own lookup treats these as one name, so a map may write any of them.
        await Assert.That(Blocks.Matching("STAINED_GLASS")).IsEquivalentTo(new[] { 95 });
        await Assert.That(Blocks.Matching("stained-glass")).IsEquivalentTo(new[] { 95 });
        await Assert.That(Blocks.Matching("  stained   glass ")).IsEquivalentTo(new[] { 95 });
    }

    [Test]
    public async Task A_data_value_selects_the_same_block()
    {
        // The nibble is a colour or variant; a rule naming the block names every one of them.
        await Assert.That(Blocks.Matching("stained glass:5")).IsEquivalentTo(new[] { 95 });
    }

    [Test]
    public async Task A_multi_pattern_match_resolves_each_pattern()
        => await Assert.That(Blocks.Matching("air;water")).IsEquivalentTo(new[] { 0, 8 });

    [Test]
    public async Task An_unknown_name_resolves_to_nothing()
    {
        await Assert.That(Blocks.Matching("some future block")).IsEmpty();
        await Assert.That(Blocks.Matching("")).IsEmpty();
    }

    [Test]
    public async Task A_partly_unknown_match_is_reported_as_not_fully_resolved()
    {
        // "some ids" and "every id" are different answers, and a caller deleting blocks needs the second.
        await Assert.That(Blocks.Matching("stained glass;some future block")).IsEquivalentTo(new[] { 95 });
        await Assert.That(Blocks.MatchesFully("stained glass;some future block")).IsFalse();
        await Assert.That(Blocks.MatchesFully("stained glass;obsidian")).IsTrue();
        await Assert.That(Blocks.MatchesFully("")).IsFalse();
    }

    [Test]
    public async Task The_game_name_is_read_where_Bukkit_has_none()
    {
        await Assert.That(Blocks.Matching("end stone")).IsEquivalentTo(new[] { Blocks.EndStone });
        await Assert.That(Blocks.Matching("ender stone")).IsEquivalentTo(new[] { Blocks.EndStone });
        await Assert.That(Blocks.FromMaterial("red sand")).IsEqualTo((Blocks.Sand, 1));
    }

    [Test]
    public async Task A_name_both_lists_hold_is_Bukkits()
    {
        await Assert.That(Blocks.FromMaterial("grass")).IsEqualTo((Blocks.Grass, 0));
        await Assert.That(Blocks.Named("Grass")!.Id).IsEqualTo(Blocks.TallGrass);
    }
}
