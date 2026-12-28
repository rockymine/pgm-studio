using PgmStudio.Build;
using PgmStudio.Geom;
using PgmStudio.Intent;

namespace PgmStudio.Export.Tests;

/// <summary>A chest and a thing that want one column: the thing stands.</summary>
public sealed class ChestOrderWorldTests
{
    private const string Board = """
        {"symmetry":{"mode":"rot_180","centerX":0,"centerZ":0},
         "dressing":{"styles":{"floor":{"kind":"recipe","label":"LABEL","parts":[{"name":"walls","blocks":BLOCKS}]}},
                     "props":[{"kind":"recipe","id":"deck","style":"floor","x":12,"z":8},{"kind":"chest","id":"box","x":12,"z":8}]},
         "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
            {"id":"plate","type":"rectangle","operation":"add","min_x":-30,"min_z":-30,"max_x":30,"max_z":30,"height":6}],"groups":[]}}]}
        """;

    /// <summary>A floor seven blocks square with a post at each corner.</summary>
    private static readonly string Blocks = "[" + string.Join(",",
        from x in Enumerable.Range(-3, 7)
        from z in Enumerable.Range(-3, 7)
        from y in new[] { 0, 4 }
        where y == 0 || Math.Abs(x) == 3 && Math.Abs(z) == 3
        select $"[{x},{y},{z},5,0]") + "]";

    [Test]
    [Arguments("object")]
    [Arguments("boulder")]
    public async Task A_thing_with_a_floor_stands_where_a_chest_wants_the_same_column(string label)
    {
        var built = BuiltWorlds.Of(Board.Replace("LABEL", label).Replace("BLOCKS", Blocks),
            new MapIntent { Symmetry = new Fold(FoldMode.Rot180) }, pastRefusals: true);

        await Assert.That(built.Provenance.Every.Any(held => held.Held.Piece.Unit == "deck")).IsTrue();
        await Assert.That(built.Provenance.Every.Any(held => held.Held.Piece.Unit == "box")).IsFalse();
        await Assert.That(built.Declines.Single().Line).Contains("box");
    }

    [Test]
    [Arguments("object")]
    [Arguments("boulder")]
    public async Task A_chest_with_a_height_stands_on_the_floor_of_a_thing(string label)
    {
        var map = Board.Replace("LABEL", label).Replace("BLOCKS", Blocks)
            .Replace("\"id\":\"box\",\"x\":12,\"z\":8", "\"id\":\"box\",\"x\":12,\"z\":8,\"height\":{\"at\":7}")
            .Replace("\"props\":[", $"\"placement\":[{{\"id\":\"prop off {label}\",\"for\":[\"box\"],\"masks\":[]}}],\"props\":[");

        var built = BuiltWorlds.Of(map, new MapIntent { Symmetry = new Fold(FoldMode.Rot180) }, pastRefusals: true);

        await Assert.That(built.Declines).IsEmpty();
        await Assert.That(built.World.GetBlock(12, 7, 8).Id).IsEqualTo(Minecraft.Palette.Blocks.Chest);
    }
}
