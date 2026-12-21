using PgmStudio.Domain;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Export.Tests;

/// <summary>A map built at several of its stages, the copies side by side.</summary>
public sealed class StagedWorldTests
{
    // A plate ten thick with a level raising x −10 to 10 to the top of course 29.
    private const string Hill =
        """
        {"setup":{"mirror_mode":"none","center":{"cx":0,"cz":0}},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
          {"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":10}],
         "groups":[]} }],
         "modifiers": [
           { "id": "hill", "op": "level", "top": 30, "inner": 1, "outer": 1,
             "mask": { "areas": [ { "kind": "polygon", "points": [[-10, -20], [10, -20], [10, 20], [-10, 20]] } ], "mirror": false } } ]}
        """;

    private static MapIntent Intent() => new()
    {
        Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
        Spawns = [new SpawnIntent { Team = "red", Point = new Pt(-30, 11, -30), Yaw = 0 }],
    };

    private static int Top(Minecraft.Anvil.VoxelWorld world, int x, int z)
    {
        for (var y = 255; y >= 0; y--)
            if (world.GetBlock(x, y, z).Id != 0) return y;
        return -1;
    }

    // The plate with a mesa standing on it, a modifier stating an id and one stating none.
    private const string Stood =
        """
        {"setup":{"mirror_mode":"none","center":{"cx":0,"cz":0}},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
          {"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":10},
          {"id":"mesa","type":"rectangle","operation":"add","height_mode":"level","min_x":20,"min_z":20,"max_x":30,"max_z":30,"height":18}],
         "groups":[]} }],
         "modifiers": [
           { "id": "hill", "op": "level", "top": 30, "inner": 1, "outer": 1,
             "mask": { "areas": [ { "kind": "polygon", "points": [[-10, -20], [10, -20], [10, 20], [-10, 20]] } ], "mirror": false } },
           { "op": "level", "top": 14, "inner": 1, "outer": 1,
             "mask": { "areas": [ { "kind": "polygon", "points": [[-30, -30], [-20, -30], [-20, -20], [-30, -20]] } ], "mirror": false } } ]}
        """;

    [Test]
    public async Task The_stages_of_a_map_are_its_ground_history_then_the_build()
    {
        var history = SketchRasterizer.GroundHistory(Stood).Select(made => made.Stage).ToList();
        var stages = StagedWorld.StagesOf(Stood);

        await Assert.That(history.Count).IsEqualTo(4 + GroundFixes.Count);
        await Assert.That(history[1]).IsEqualTo("shape mesa");
        await Assert.That(stages.ToList()).IsEquivalentTo(history.Concat(StagedWorld.BuildStagesOf(Stood)).ToList());
    }

    [Test]
    public async Task A_map_is_built_to_every_stage_its_history_names()
    {
        var tops = SketchRasterizer.GroundHistory(Stood)
            .Select(made => StagedWorld.BuildAt(Stood, Intent(), made.Stage).World)
            .Select(world => (Mesa: Top(world, 25, 25), Hill: Top(world, 0, 0), Flat: Top(world, -25, -25))).ToList();

        await Assert.That(tops[0]).IsEqualTo((9, 9, 9));
        await Assert.That(tops[1]).IsEqualTo((17, 9, 9));
        await Assert.That(tops[2]).IsEqualTo((17, 29, 9));
        await Assert.That(tops[3]).IsEqualTo((17, 29, 13));
    }

    [Test]
    public async Task With_wool_each_column_is_painted_by_the_stage_that_laid_it()
    {
        var built = StagedWorld.BuildAt(Stood, Intent(), "ground", wool: true);

        // The mesa is a standing place, the hill a modifier and the plate round them the drawn shapes.
        await Assert.That(built.World.GetBlock(25, 17, 25)).IsEqualTo((Blocks.Wool, StageWool.Colours[Vocabulary.BuildStepKinds.Place]));
        await Assert.That(built.World.GetBlock(0, 29, 0)).IsEqualTo((Blocks.Wool, StageWool.Colours[Vocabulary.BuildStepKinds.Modifier]));
        await Assert.That(built.World.GetBlock(35, 9, -35)).IsEqualTo((Blocks.Wool, StageWool.Colours[Vocabulary.BuildStepKinds.Shapes]));
        await Assert.That(built.World.GetBlock(35, 0, -35).Id).IsNotEqualTo(Blocks.Wool)
            .Because("bedrock under the ground is kept");
    }

    [Test]
    public async Task Without_wool_the_ground_keeps_its_paint()
    {
        var built = StagedWorld.BuildAt(Stood, Intent(), "ground");

        await Assert.That(built.World.GetBlock(25, 17, 25).Id).IsNotEqualTo(Blocks.Wool);
    }

    [Test]
    public async Task Each_stage_stands_beside_the_last_as_the_build_stood_then()
    {
        var staged = StagedWorld.SideBySide(Hill, Intent(), ["shapes", "modifier hill", "gameplay"]);

        await Assert.That(staged.Copies.Select(copy => copy.Stage).ToList())
            .IsEquivalentTo(new[] { "shapes", "modifier hill", "gameplay" });
        await Assert.That(staged.Copies[1].OffsetX).IsGreaterThan(staged.Copies[0].OffsetX + 80);
        await Assert.That(staged.Copies[2].OffsetX).IsGreaterThan(staged.Copies[1].OffsetX + 80);

        // Before the modifier the middle is the plate; after it, the middle stands raised.
        var shapesTop = Top(staged.World, staged.Copies[0].OffsetX, 0);
        var hillTop = Top(staged.World, staged.Copies[1].OffsetX, 0);
        await Assert.That(shapesTop).IsEqualTo(9);
        await Assert.That(hillTop).IsGreaterThan(shapesTop);

        // Every copy is signed with its stage, two past the last chunk row the board holds (z 47), facing south.
        await Assert.That(staged.World.GetBlock(staged.Copies[0].OffsetX, 1, 49).Id).IsEqualTo(Blocks.Bedrock);
        await Assert.That(staged.World.GetBlock(staged.Copies[0].OffsetX, 1, 50).Id).IsEqualTo(Blocks.WallSign);
    }

    [Test]
    public async Task A_stage_the_map_does_not_have_is_refused()
    {
        await Assert.That(() => StagedWorld.BuildAt(Hill, Intent(), "modifier river")).Throws<ArgumentException>();
        await Assert.That(() => StagedWorld.BuildAt(Hill, Intent(), "lofts")).Throws<ArgumentException>();
    }

    [Test]
    public async Task A_long_stage_name_runs_on_over_signs_side_by_side_and_is_kept_whole()
    {
        const string Stage = "7e the wool section carved: its inside, its two gates, the void gap and the voids beside the lane";
        var signs = StagedWorld.Signs(9, Stage);

        await Assert.That(signs.Count).IsGreaterThan(1);
        await Assert.That(signs.All(sign => sign.Count is > 0 and <= 4)).IsTrue();
        var lines = signs.SelectMany(sign => sign).ToList();
        await Assert.That(lines[0].Text).IsEqualTo("stage 9");
        await Assert.That(lines.All(line => line.Text.Length <= StagedWorld.SignLineLength)).IsTrue();
        await Assert.That(string.Join(" ", lines.Skip(1).Select(line => line.Text))).IsEqualTo(Stage);

        var built = StagedWorld.BuildAt(Hill, Intent(), "ground");
        var signZ = built.World.ChunkBounds!.Value.MaxZ + 3;
        var staged = StagedWorld.SideBySide([Stage], _ => StagedWorld.Stood.Of(built));
        var row = Enumerable.Range(-8, 17).Where(x => staged.World.GetBlock(x, 1, signZ).Id == Blocks.WallSign).ToList();
        await Assert.That(row.Count).IsEqualTo(signs.Count);
        await Assert.That(row.Max() - row.Min()).IsEqualTo(signs.Count - 1);
    }

    [Test]
    public async Task A_word_longer_than_a_line_is_cut_across_lines()
    {
        var lines = StagedWorld.Signs(1, "abcdefghijklmnopqrstuvwxyz").SelectMany(sign => sign).Skip(1).ToList();

        await Assert.That(lines.Select(line => line.Text).ToList()).IsEquivalentTo(new[] { "abcdefghijklmno", "pqrstuvwxyz" });
    }
}
