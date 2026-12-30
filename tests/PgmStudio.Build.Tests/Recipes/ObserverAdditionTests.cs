using fNbt;
using PgmStudio.Build.Builder;
using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.FlagPosts;
using PgmStudio.Build.Recipes.Observers;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>The observer's head, the wrapping of a map's name and a flag's patterns.</summary>
public sealed class ObserverAdditionTests
{
    private const string Picture = "925c3eb1503bffe5f7437d71e0019a8d78ecdd8eb70227de6936f298ff340cec";

    private static VoxelWorld Placed(Stamp stamp)
    {
        var world = new VoxelWorld();
        Placer.Place(world, new WorldProvenance(), stamp,
            new Piece(ObserverRecipe.Piece, new Placement(new Frame((0, 0)), new Height.Absolute(90))));
        return world;
    }

    private static string[] NameSign(string name, params string[] modes) =>
        ObserverRecipe.Build(ObserverRecipe.Default([Side.North], name, ["alice"], modes)).Parts.OfType<StampPart>()
            .SelectMany(part => part.Tiles ?? []).First(tile => tile.Get<NbtString>("id")!.Value == "Sign") is var sign
            ? [.. Enumerable.Range(1, 4).Select(line => sign.Get<NbtString>($"Text{line}")!.Value)]
            : [];

    private static string Text(string line) => System.Text.Json.JsonDocument.Parse(line).RootElement.GetProperty("text").GetString()!;

    [Test]
    public async Task A_stated_head_stands_over_the_authors_block_of_every_holder_and_looks_as_its_signs_do()
    {
        var stand = ObserverRecipe.Default([Side.North, Side.South], "Outback", ["alice"], ["ctw"]) with { Head = Picture };

        var world = Placed(ObserverRecipe.Build(stand));

        var heads = Contents.Tiles(world).Where(tile => tile.Get<NbtString>("id")!.Value == "Skull").ToList();
        await Assert.That(heads.Count).IsEqualTo(2);
        await Assert.That(heads.Select(head => (int)head.Get<NbtByte>("Rot")!.Value).Order()).IsEquivalentTo(new[] { 0, 8 });
        foreach (var head in heads)
        {
            var at = BlockTiles.PlaceOf(head);
            await Assert.That(world.GetBlock(at.X, at.Y, at.Z).Id).IsEqualTo(Blocks.MobHead);
            await Assert.That(world.GetBlock(at.X, at.Y - 1, at.Z).Id).IsEqualTo(Blocks.Bedrock);
        }
    }

    [Test]
    public async Task A_name_that_fits_one_line_keeps_its_rules() =>
        await Assert.That(NameSign("Outback", "ctw").Select(Text)).IsEquivalentTo(new[] { "===", "[CTW]", "Outback", "===" });

    [Test]
    public async Task A_name_over_a_line_wraps_and_gives_up_the_closing_rule_first()
    {
        await Assert.That(NameSign("The Forgotten Valley", "ctw").Select(Text)).IsEquivalentTo(new[] { "===", "[CTW]", "The Forgotten", "Valley" });
        await Assert.That(NameSign("The Forgotten Valley").Select(Text)).IsEquivalentTo(new[] { "===", "The Forgotten", "Valley", "===" });
    }

    [Test]
    public async Task A_name_over_two_lines_gives_up_both_rules() =>
        await Assert.That(NameSign("Kingdom Fortress Stronghold", "ctw").Select(Text))
            .IsEquivalentTo(new[] { "[CTW]", "Kingdom", "Fortress", "Stronghold" });

    [Test]
    [Arguments(false, "bl")]
    [Arguments(true, "br")]
    public async Task A_flags_banner_takes_its_patterns_and_a_mirrored_side_swaps_them(bool mirrored, string pattern)
    {
        var stamp = FlagPostRecipe.Build(new BannerSettings("red", Patterns: [new BannerPattern("bl", "white")], Mirrored: mirrored));

        var tile = Contents.Tiles(Placed(stamp)).Single();

        await Assert.That(((NbtCompound)tile.Get<NbtList>("Patterns")![0]).Get<NbtString>("Pattern")!.Value).IsEqualTo(pattern);
    }
}
