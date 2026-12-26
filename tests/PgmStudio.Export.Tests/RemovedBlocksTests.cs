using PgmStudio.Build.Builder;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Export.Tests;

public sealed class RemovedBlocksTests
{
    private const string Layout =
        """
        {"modifiers":[CAVE],"layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
          {"id":"plate","type":"rectangle","operation":"add","min_x":-24,"min_z":-24,"max_x":24,"max_z":24,"height":20}],"groups":[]}}]}
        """;

    private const string Cave =
        """{"id":"way","op":"tunnel","mouth":0,"cover":1,"dress":false,"mask":{"areas":[{"type":"polyline","vertices":[[-14,0,6],[0,6,8],[14,0,6]],"radius":2.5}],"mirror":false}}""";

    [Test]
    public async Task The_removed_blocks_of_a_cave_are_those_the_map_has_without_it()
    {
        var (with, without) = (Built(Layout.Replace("CAVE", Cave)), Built(Layout.Replace("CAVE", "")));

        var asked = RecordNarrowing.Narrow(with.Provenance, step => step.Piece.Unit == "way", new HashSet<string> { StepBlocks.Removed })
            .SelectMany(step => step.Removed).SelectMany(part => part.Columns)
            .SelectMany(column => column.Value.Courses().Select(y => new BlockPlace(column.Key.X, y, column.Key.Z))).ToHashSet();
        var gone = new HashSet<BlockPlace>();
        for (var x = -24; x < 24; x++)
            for (var z = -24; z < 24; z++)
                for (var y = 0; y < 24; y++)
                    if (without.World.GetBlock(x, y, z).Id != 0 && with.World.GetBlock(x, y, z).Id == 0)
                        gone.Add(new BlockPlace(x, y, z));

        await Assert.That(gone).IsNotEmpty();
        await Assert.That(asked).IsEquivalentTo(gone);
    }

    private static BuiltWorld Built(string layout) => BuiltWorlds.Of(layout, new MapIntent(), pastRefusals: true);
}
