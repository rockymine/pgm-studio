using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Minecraft.Tests;

/// <summary>
/// PGM material matches → blocks (<see cref="Blocks"/>), and what a name no block has answers.
/// </summary>
public sealed class BlockMaterialTests
{
    [Test]
    public async Task A_plain_name_resolves()
        => await Assert.That(Blocks.Matching("stained glass")).IsEquivalentTo(new (int, int?)[] { (95, null) });

    [Test]
    public async Task Separators_and_case_do_not_matter()
    {
        // PGM's own lookup treats these as one name, so a map may write any of them.
        await Assert.That(Blocks.Matching("STAINED_GLASS")).IsEquivalentTo(new (int, int?)[] { (95, null) });
        await Assert.That(Blocks.Matching("stained-glass")).IsEquivalentTo(new (int, int?)[] { (95, null) });
        await Assert.That(Blocks.Matching("  stained   glass ")).IsEquivalentTo(new (int, int?)[] { (95, null) });
    }

    [Test]
    public async Task A_stated_data_value_selects_that_one_alone_and_none_selects_every_one()
    {
        var lime = Blocks.Matching("stained glass:5;stone");

        await Assert.That((lime.Selects(95, 5), lime.Selects(95, 0), lime.Selects(1, 0), lime.Selects(1, 3), lime.Selects(20, 5)))
            .IsEqualTo((true, false, true, true, false));
        await Assert.That(Blocks.Matching("stained glass:0").Selects(95, 5)).IsFalse();
        await Assert.That(Blocks.Matching("stained glass").Selects(95, 5)).IsTrue();
        await Assert.That(Blocks.Matching("red sand").Selects(12, 0)).IsFalse();
    }

    [Test]
    public async Task A_multi_pattern_match_resolves_each_pattern()
        => await Assert.That(Blocks.Matching("air;water")).IsEquivalentTo(new (int, int?)[] { (0, null), (8, null) });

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
        await Assert.That(Blocks.Matching("stained glass;some future block")).IsEquivalentTo(new (int, int?)[] { (95, null) });
        await Assert.That(Blocks.MatchesFully("stained glass;some future block")).IsFalse();
        await Assert.That(Blocks.MatchesFully("stained glass;obsidian")).IsTrue();
        await Assert.That(Blocks.MatchesFully("")).IsFalse();
    }

    [Test]
    public async Task The_game_name_is_read_where_Bukkit_has_none()
    {
        await Assert.That(Blocks.Matching("end stone")).IsEquivalentTo(new (int, int?)[] { (Blocks.EndStone, null) });
        await Assert.That(Blocks.Matching("ender stone")).IsEquivalentTo(new (int, int?)[] { (Blocks.EndStone, null) });
        await Assert.That(Blocks.FromMaterial("red sand")).IsEqualTo((Blocks.Sand, 1));
    }

    [Test]
    public async Task Every_block_of_the_catalogue_has_a_material_that_names_it_again()
    {
        var lost = Blocks.All.Select(entry => new BlockState(entry.Id, entry.Data)).Where(block => Blocks.FromMaterial(Blocks.MaterialOf(block)) != (block.Id, block.Data));
        await Assert.That(lost).IsEmpty();
        await Assert.That(() => Blocks.MaterialOf(new BlockState(4000))).Throws<ArgumentException>();
    }

    [Test]
    public async Task A_name_both_lists_hold_is_Bukkits()
    {
        await Assert.That(Blocks.FromMaterial("grass")).IsEqualTo((Blocks.Grass, 0));
        await Assert.That(Blocks.Named("Grass")!.Id).IsEqualTo(Blocks.TallGrass);
    }
}
