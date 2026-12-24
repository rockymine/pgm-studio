using PgmStudio.Minecraft.Palette;
using PgmStudio.Render.Colour;

namespace PgmStudio.Render.Tests.Colour;

/// <summary>
/// What a biome does to a block's colour. The claims are the ones the rescale rests on: an untinted block is
/// itself everywhere, a tinted one moves with the biome, the biome the palette was baked at moves nothing,
/// and swampland is two-tone over a column while every other biome is flat.
/// </summary>
public sealed class BiomeTintTests
{
    private const int GrassBlock = 2;
    private const int OakLeaves = 18;
    private const int SpruceLeaves = 18;
    private const int Cobblestone = 4;

    [Test]
    public async Task A_block_the_biome_does_not_touch_is_itself_everywhere()
    {
        await Assert.That(Blocks.TintOf(Cobblestone, 0)).IsEqualTo(TintChannel.None);
        await Assert.That(BiomeColours.PackedRgb(Cobblestone, 0, Biome.Desert, 0, 0))
            .IsEqualTo(Blocks.PackedRgb(Cobblestone, 0));
    }

    /// <summary>The forest tint is what the palette baked in, so a forest column is the stored colour and the
    /// rescale is a no-op there. Every render before a biome could be sampled showed exactly this.</summary>
    [Test]
    public async Task The_biome_the_palette_was_baked_at_moves_nothing()
    {
        await Assert.That(BiomeColours.PackedRgb(GrassBlock, 0, Biome.Forest, 0, 0))
            .IsEqualTo(Blocks.PackedRgb(GrassBlock, 0));
    }

    /// <summary>A grass block's texture is nearly white, so its colour in a biome is that biome's own grass
    /// colour — which is what makes a desert board read as desert in a picture.</summary>
    [Test]
    public async Task Grass_takes_the_biomes_own_colour()
    {
        var desert = BiomeColours.PackedRgb(GrassBlock, 0, Biome.Desert, 0, 0);

        await Assert.That(desert).IsNotEqualTo(Blocks.PackedRgb(GrassBlock, 0));
        await Assert.That((uint)desert).IsEqualTo(BiomeTint.Of(Biome.Desert, TintChannel.Grass, 0, 0));
    }

    /// <summary>Oak leaves follow the ground; spruce leaves carry the constant tint the game applies to them
    /// everywhere, so they are the same green in a desert as in a forest.</summary>
    [Test]
    public async Task Only_the_biome_tinted_woods_leaves_move()
    {
        await Assert.That(Blocks.TintOf(OakLeaves, 0)).IsEqualTo(TintChannel.Foliage);
        await Assert.That(Blocks.TintOf(SpruceLeaves, 1)).IsEqualTo(TintChannel.None);
        await Assert.That(BiomeColours.PackedRgb(SpruceLeaves, 1, Biome.Desert, 0, 0))
            .IsEqualTo(Blocks.PackedRgb(SpruceLeaves, 1));
        await Assert.That(BiomeColours.PackedRgb(OakLeaves, 0, Biome.Desert, 0, 0))
            .IsNotEqualTo(Blocks.PackedRgb(OakLeaves, 0));
    }

    /// <summary>A leaf in a biome is the biome's foliage colour, darker by one share on every channel, so a flat
    /// picture shows the hue a picture of the game's sprites shows.</summary>
    [Test]
    [Arguments(18, 0), Arguments(18, 3), Arguments(161, 0), Arguments(161, 1), Arguments(106, 0)]
    public async Task Leaves_show_the_hue_of_the_biomes_foliage(int id, int data)
    {
        var tint = BiomeTint.Of(Biome.Savanna, TintChannel.Foliage, 0, 0);
        var shown = (uint)BiomeColours.PackedRgb(id, data, Biome.Savanna, 0, 0);
        double Share(int shift) => (double)((shown >> shift) & 0xFF) / ((tint >> shift) & 0xFF);

        await Assert.That(Share(16)).IsEqualTo(Share(8)).Within(0.03);
        await Assert.That(Share(0)).IsEqualTo(Share(8)).Within(0.03);
    }

    /// <summary>The game colours a lily pad alike in every biome.</summary>
    [Test]
    public async Task A_lily_pad_keeps_its_colour_in_every_biome() =>
        await Assert.That(BiomeColours.PackedRgb(Blocks.LilyPad, 0, Biome.Savanna, 0, 0))
            .IsEqualTo(Blocks.PackedRgb(Blocks.LilyPad, 0));

    /// <summary>Every biome but swampland answers one grass colour over the whole board; swampland answers
    /// two, which is what makes its ground read splotchy whatever a field says about it.</summary>
    [Test]
    public async Task Swampland_is_the_one_biome_whose_grass_varies_over_the_board()
    {
        var flatSeen = new HashSet<uint>();
        var swampSeen = new HashSet<uint>();
        for (var x = 0; x < 400; x += 7)
            for (var z = 0; z < 400; z += 7)
            {
                flatSeen.Add(BiomeTint.Of(Biome.Forest, TintChannel.Grass, x, z));
                swampSeen.Add(BiomeTint.Of(Biome.Swampland, TintChannel.Grass, x, z));
            }

        await Assert.That(flatSeen.Count).IsEqualTo(1);
        await Assert.That(swampSeen.Count).IsEqualTo(2);
    }

    /// <summary>Water is white everywhere but swampland, which is the one biome that tints it.</summary>
    [Test]
    public async Task Only_swampland_tints_water()
    {
        await Assert.That(BiomeTint.Of(Biome.Jungle, TintChannel.Water, 0, 0))
            .IsEqualTo(BiomeTint.ReferenceWater);
        await Assert.That(BiomeTint.Of(Biome.Swampland, TintChannel.Water, 0, 0))
            .IsNotEqualTo(BiomeTint.ReferenceWater);
    }

    /// <summary>Every biome 1.8 stores is named, once: the forty base ids and the twenty-one mutations past
    /// 128, cold beach among them.</summary>
    [Test]
    public async Task Every_biome_the_game_stores_is_named_once()
    {
        await Assert.That(Biome.All.Length).IsEqualTo(61);
        await Assert.That(Biome.All.Select(biome => biome.Id).Distinct().Count()).IsEqualTo(61);
        await Assert.That(Biome.NameOf(Biome.ColdBeach)).IsEqualTo("Cold beach");
        await Assert.That(Biome.All.Count(biome => biome.Id > 128)).IsEqualTo(21);
    }

    /// <summary>A mutated biome takes its parent's colours, the three that override the colour map included.</summary>
    [Test]
    public async Task A_mutated_biome_is_the_colour_of_its_parent()
    {
        foreach (var (mutated, parent) in new (byte, byte)[] { (157, Biome.RoofedForest), (134, Biome.Swampland), (165, Biome.Mesa), (130, Biome.Desert) })
        {
            var (child, source) = (Biome.Row(mutated)!.Value, Biome.Row(parent)!.Value);
            await Assert.That((child.Grass, child.Foliage, child.Water)).IsEqualTo((source.Grass, source.Foliage, source.Water));
        }
    }

    /// <summary>Roofed forest averages the forest's grass with a fixed brown, which is the darker floor it is
    /// known for; its leaves stay the forest's.</summary>
    [Test]
    public async Task Roofed_forest_darkens_the_forest_grass_and_keeps_its_leaves()
    {
        var forest = Biome.Row(Biome.Forest)!.Value;
        var roofed = Biome.Row(Biome.RoofedForest)!.Value;

        await Assert.That(roofed.Grass).IsEqualTo(((forest.Grass & 0xFEFEFE) + 0x28340A) >> 1);
        await Assert.That(roofed.Foliage).IsEqualTo(forest.Foliage);
    }

    /// <summary>Biomes of one colour are named as one another's, and a biome of its own colour shares with
    /// none: river is the ocean's green, plains the beach's, and cold beach sits just off the frozen ones.</summary>
    [Test]
    public async Task A_biome_names_the_ones_that_are_the_same_colour()
    {
        var plains = Biome.SharingTint(Biome.Plains).Select(biome => biome.Name).ToList();

        await Assert.That(plains).IsEquivalentTo(new[] { "Beach", "Sunflower plains" });
        await Assert.That(Biome.SharingTint(Biome.River).Select(biome => biome.Name)).Contains("Ocean");
        await Assert.That(Biome.SharingTint(Biome.ColdBeach)).IsEmpty();
        await Assert.That(Biome.SharingTint(Biome.IcePlains).Count()).IsEqualTo(7);
    }

    /// <summary>Every biome the picker offers has a tint of its own to show, and one no row names falls to
    /// plains rather than to nothing.</summary>
    [Test]
    public async Task Every_named_biome_answers_a_tint_and_an_unnamed_one_falls_to_plains()
    {
        foreach (var biome in Biome.All)
            await Assert.That(BiomeTint.Of(biome.Id, TintChannel.Grass, 0, 0)).IsNotEqualTo(0u);

        await Assert.That(BiomeTint.Of(200, TintChannel.Grass, 0, 0))
            .IsEqualTo(BiomeTint.Of(Biome.Plains, TintChannel.Grass, 0, 0));
    }
}
