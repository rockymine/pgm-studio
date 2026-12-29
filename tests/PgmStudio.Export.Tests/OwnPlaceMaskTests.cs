using PgmStudio.Build.Place;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Export.Tests;

/// <summary>Goals, walls and rooms a mask names by their own blocks, and the group of full blocks.</summary>
public sealed class OwnPlaceMaskTests
{
    private const string Layout = """{"layers":[{"id":"ground","base_y":0,"layout":{"shapes":[],"groups":[]}}]}""";

    [Test]
    [Arguments("goal", true)]
    [Arguments("wall", true)]
    [Arguments("spawn", true)]
    [Arguments("woolRoom", true)]
    [Arguments("spawn ground", false)]
    public async Task A_mask_looks_for_a_goal_wall_or_room_at_its_own_place(string of, bool read)
    {
        var (_, wrong) = PaintRuleReader.Asked($$"""[{"kind":"blocks","of":"{{of}}"}]""", Layout);

        await Assert.That(wrong.Count == 0).IsEqualTo(read);
    }

    [Test]
    public async Task The_goals_name_the_blocks_of_every_goal_and_no_other()
    {
        var record = new WorldProvenance();
        record.LayRect(1, 1, 2, 2, 10, 11, new PieceId(PieceKinds.Destroyable, "red", 0));
        record.LayRect(8, 8, 8, 8, 10, 10, new PieceId(PieceKinds.Core, "blue", 0));
        record.LayRect(20, 20, 20, 20, 10, 10, new PieceId(PieceKinds.Wall, "w", 0));

        var places = PiecePlaces.Of(record, [], null, PlayRegions.Goal, null);

        await Assert.That(places.Keys).IsEquivalentTo(new Column[] { (1, 1), (2, 1), (1, 2), (2, 2), (8, 8) });
    }

    [Test]
    public async Task Full_blocks_are_those_that_fill_their_cube()
    {
        var full = BlockGroups.Named(BlockGroups.Full)!.Blocks.Select(block => block.Id).ToHashSet();

        await Assert.That(full.Contains(Blocks.Stone)).IsTrue();
        await Assert.That(full.Contains(Blocks.Torch) || full.Contains(Blocks.GlassPane)).IsFalse();
    }
}
