using PgmStudio.Build.Builder;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Export.Tests;

/// <summary>A build record played back is the map that was built.</summary>
public sealed class RecordPlaybackTests
{
    private const string Layout =
        """
        {"symmetry":{"mode":"MODE","centerX":0,"centerZ":0},
         "modifiers":[{"id":"way","op":"tunnel","mouth":0,"cover":1,"mask":{"areas":[{"type":"polyline","vertices":[[-30,4,6],[0,4,6],[30,4,6]],"radius":2.5}],"mirror":true}}],
         "paint":[{"id":"road","label":"path","material":{"kind":"solid","id":4},"outline":{"type":"polyline","vertices":[[-30,18],[30,18]],"radius":1.5}}],
         "dressing":{"recipes":{"birch":{"kind":"tree","species":"birch","height":9}},"pieces":[
           {"kind":"house","id":"mill","wings":[{"corners":[[8,24],[18,32]]}]},
           {"kind":"tree","id":"birch","x":26,"z":30,"recipe":"birch","seed":9},
           {"kind":"fluid","id":"mere","shape":"pool","outline":{"type":"rectangle","min_x":-22,"min_z":24,"max_x":-12,"max_z":32},"shallows":1,"depth":2,"level":18}]},
         "layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
           {"id":"plate","type":"rectangle","operation":"add","min_x":-40,"min_z":2,"max_x":40,"max_z":40,"height":20}],"groups":[]}}]}
        """;

    private static BuiltWorld Built(FoldMode mode, string word) =>
        BuiltWorlds.Of(Layout.Replace("MODE", word), new MapIntent { Symmetry = new Fold(mode) }, pastRefusals: true);

    [Test]
    [Arguments(FoldMode.Rot180, "rot_180")]
    [Arguments(FoldMode.MirrorZ, "mirror_z")]
    public async Task The_record_played_back_is_the_built_map_block_for_block(FoldMode mode, string word)
    {
        var built = Built(mode, word);
        var kinds = built.Provenance.Steps.Select(step => step.Piece.Kind).ToHashSet();
        await Assert.That(new[] { PieceKinds.Carve, PieceKinds.Fluid, PieceKinds.House, PieceKinds.Tree, PieceKinds.Path }.Except(kinds)).IsEmpty();

        await Assert.That(built.Provenance.Played().ColumnsDifferingFrom(built.World)).IsEmpty();
    }

    [Test]
    public async Task The_record_read_from_its_file_plays_back_the_same_map()
    {
        var built = Built(FoldMode.Rot180, "rot_180");
        var dir = Path.Combine(Path.GetTempPath(), "record-playback-" + Guid.NewGuid().ToString("N"));
        try
        {
            WorldProvenanceFile.Write(built.Provenance, dir);

            await Assert.That(WorldProvenanceFile.TryRead(dir)!.Played().ColumnsDifferingFrom(built.World)).IsEmpty();
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task The_steps_after_the_one_asked_are_not_played()
    {
        var built = Built(FoldMode.Rot180, "rot_180");
        var carve = built.Provenance.Steps.ToList().FindIndex(step => step.Piece.Kind == PieceKinds.Carve);
        var (before, after) = (built.Provenance.Played(carve), built.Provenance.Played(carve + 1));

        await Assert.That(after.ColumnsDifferingFrom(before)).IsNotEmpty();
        await Assert.That(built.Provenance.Played(0).Columns).IsEmpty();
    }
}
