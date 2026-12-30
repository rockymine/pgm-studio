using PgmStudio.Build.Recipes.StageCopies;
using fNbt;
using PgmStudio.Build.Builder;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Solve;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>A map built at several of its stages, the copies side by side.</summary>
public sealed class StagedWorldTests
{
    // A plate ten thick with a level raising x −10 to 10 to the top of course 29.
    private const string Hill =
        """
        {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
          {"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":10}],
         "groups":[]} }],
         "modifiers": [
           { "id": "hill", "op": "level", "top": 30, "inner": 1, "outer": 1,
             "mask": { "areas": [ { "type": "polygon", "vertices": [[-10, -20], [10, -20], [10, 20], [-10, 20]] } ], "mirror": false } } ]}
        """;

    private static MapIntent Intent() => new()
    {
        Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
        Spawns = [new SpawnIntent { Team = "red", X = -30, Z = -30, Height = new Height.Absolute(11), Turn = 0 }],
    };

    private static BuiltWorld At(string layoutJson, string stage, bool wool = false) =>
        StagedWorld.At(WorldBuilder.Build(layoutJson, Intent()), layoutJson, stage, wool);

    private static int Top(VoxelWorld world, int x, int z)
    {
        for (var y = 255; y >= 0; y--)
            if (world.GetBlock(x, y, z).Id != 0) return y;
        return -1;
    }

    // The plate with a mesa standing on it, a modifier stating an id and one stating none.
    private const string Stood =
        """
        {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
          {"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":10},
          {"id":"mesa","type":"rectangle","operation":"add","height_mode":"level","min_x":20,"min_z":20,"max_x":30,"max_z":30,"height":18}],
         "groups":[]} }],
         "modifiers": [
           { "id": "hill", "op": "level", "top": 30, "inner": 1, "outer": 1,
             "mask": { "areas": [ { "type": "polygon", "vertices": [[-10, -20], [10, -20], [10, 20], [-10, 20]] } ], "mirror": false } },
           { "op": "level", "top": 14, "inner": 1, "outer": 1,
             "mask": { "areas": [ { "type": "polygon", "vertices": [[-30, -30], [-20, -30], [-20, -20], [-30, -20]] } ], "mirror": false } } ]}
        """;

    [Test]
    public async Task The_stages_of_a_map_are_its_ground_history_then_the_build()
    {
        var history = SketchRasterizer.GroundHistory(Stood).Select(made => made.Name).ToList();
        var stages = StagedWorld.StagesOf(Stood);

        await Assert.That(history.Count).IsEqualTo(4 + GroundFixes.Count);
        await Assert.That(history[1]).IsEqualTo("shape:mesa");
        await Assert.That(stages.ToList()).IsEquivalentTo(history.Concat(StagedWorld.BuildStagesOf(Stood)).ToList());
    }

    [Test]
    public async Task Every_stage_the_history_names_is_read_from_one_build()
    {
        var built = WorldBuilder.Build(Stood, Intent());
        var tops = SketchRasterizer.GroundHistory(Stood)
            .Select(made => StagedWorld.At(built, Stood, made.Name).World)
            .Select(world => (Mesa: Top(world, 25, 25), Hill: Top(world, 0, 0), Flat: Top(world, -25, -25))).ToList();

        await Assert.That(tops[0]).IsEqualTo((9, 9, 9));
        await Assert.That(tops[1]).IsEqualTo((17, 9, 9));
        await Assert.That(tops[2]).IsEqualTo((17, 29, 9));
        await Assert.That(tops[3]).IsEqualTo((17, 29, 13));
    }

    [Test]
    public async Task With_wool_each_column_is_painted_by_the_stage_that_laid_it()
    {
        var built = At(Stood, "ground", wool: true);

        // The mesa is a standing place, the hill a modifier and the plate round them the drawn shapes.
        await Assert.That(built.World.GetBlock(25, 17, 25)).IsEqualTo((Blocks.Wool, StageWool.Colours[GroundKinds.Place]));
        await Assert.That(built.World.GetBlock(0, 29, 0)).IsEqualTo((Blocks.Wool, StageWool.Colours[GroundKinds.Modifier]));
        await Assert.That(built.World.GetBlock(35, 9, -35)).IsEqualTo((Blocks.Wool, StageWool.Colours[GroundKinds.Shapes]));
        await Assert.That(built.World.GetBlock(35, 0, -35).Id).IsNotEqualTo(Blocks.Wool)
            .Because("bedrock under the ground is kept");
    }

    [Test]
    public async Task Without_wool_the_ground_keeps_its_paint()
    {
        var built = At(Stood, "ground");

        await Assert.That(built.World.GetBlock(25, 17, 25).Id).IsNotEqualTo(Blocks.Wool);
    }

    [Test]
    public async Task Each_stage_stands_beside_the_last_as_the_build_stood_then()
    {
        var staged = StagedWorld.SideBySide(WorldBuilder.Build(Hill, Intent()), Hill, ["shapes", "modifier:hill", "game pieces"]);

        await Assert.That(staged.Copies.Select(copy => copy.Stage).ToList())
            .IsEquivalentTo(new[] { "shapes", "modifier:hill", "game pieces" });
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
    public async Task The_wool_is_one_paint_step_that_leaves_every_owner()
    {
        var (plain, wool) = (At(Stood, "game pieces"), At(Stood, "game pieces", wool: true));

        var step = wool.Provenance.Steps[^1];
        await Assert.That(wool.Provenance.Steps.Count).IsEqualTo(plain.Provenance.Steps.Count + 1);
        await Assert.That((step.Operation, step.Laid.Count, step.Removed.Count)).IsEqualTo((BuildOperations.Paint, 0, 0));
        await Assert.That(new[] { GroundKinds.Shapes, GroundKinds.Place, GroundKinds.Modifier }.Except(step.Coloured.Select(part => part.Name!))).IsEmpty();
        await Assert.That(wool.Provenance.BlockAt(0, 29, 0)!.Value.Piece).IsEqualTo(plain.Provenance.BlockAt(0, 29, 0)!.Value.Piece);
        await Assert.That(wool.Provenance.BlockAt(0, 29, 0)!.Value.Colour).IsEqualTo(GroundKinds.Modifier);
        await Assert.That(wool.World.ColumnsDifferingFrom(plain.World).Except(step.Columns)).IsEmpty();
    }

    [Test]
    public async Task Every_block_of_a_row_belongs_to_the_copy_it_stands_in()
    {
        string[] stages = ["shapes", "game pieces", "shapes"];
        var built = stages.Distinct().ToDictionary(stage => stage, stage => At(Hill, stage));
        var staged = StagedWorld.SideBySide(stages, stage => StagedWorld.Stood.Of(built[stage]));

        await Assert.That(staged.Record.Pieces.Select(piece => (piece.Id.Unit, piece.Placement.Frame.Origin.X)))
            .IsEquivalentTo(staged.Copies.Select(copy => (copy.Stage, copy.OffsetX)));
        await Assert.That(staged.Record.Pieces.Count).IsEqualTo(3);
        foreach (var piece in staged.Record.Pieces)
        {
            var source = WorldColumns.Of(built[piece.Id.Unit].World).ToDictionary(column => new Column(column.X, column.Z), column => column.Runs);
            var body = staged.Record.LaidBox(piece.Id, StampParts.Body)!.Value;
            var copied = WorldColumns.Of(staged.World, body).ToDictionary(column => new Column(column.X - piece.Placement.Frame.Origin.X, column.Z), column => column.Runs);
            await Assert.That(copied.Count).IsEqualTo(source.Count);
            await Assert.That(source.All(column => copied[column.Key].SequenceEqual(column.Value))).IsTrue();
        }
        await Assert.That(WorldColumns.Of(staged.World).All(column => column.Runs.All(run => staged.Record.BlockAt(column.X, run.YTopCourse, column.Z) is not null))).IsTrue();
    }

    [Test]
    public async Task A_copy_keeps_its_tile_entities_and_its_biomes()
    {
        var built = At(Hill, "populate");
        for (var x = -40; x < 40; x++) built.World.SetBiome(x, 0, (byte)(x + 50));
        built.World.SetBlock(5, 40, 5, Blocks.Chest, 3);
        built.World.AddTileEntity(5, 5, new NbtCompound { new NbtString("id", "Chest"), new NbtInt("x", 5), new NbtInt("y", 40), new NbtInt("z", 5) });
        var staged = StagedWorld.SideBySide(["ground", "populate"], stage => StagedWorld.Stood.Of(built));

        var (second, tiles) = (staged.Copies[1].OffsetX, Tiles(built.World).ToList());
        await Assert.That(tiles).Contains(("Chest", 5, 40, 5));
        await Assert.That(tiles.Select(tile => tile with { X = tile.X + second }).Except(Tiles(staged.World))).IsEmpty();
        await Assert.That(Enumerable.Range(-40, 80).All(x => staged.World.GetBiome(x + second, 0) == x + 50)).IsTrue();
    }

    private static IEnumerable<(string Id, int X, int Y, int Z)> Tiles(VoxelWorld world) =>
        world.Chunks.Values.SelectMany(chunk => chunk.TileEntities).Select(tile =>
            (tile.Get<NbtString>("id")!.Value, tile.Get<NbtInt>("x")!.Value, tile.Get<NbtInt>("y")!.Value, tile.Get<NbtInt>("z")!.Value));

    [Test]
    public async Task A_stage_leaves_the_build_as_it_is()
    {
        var built = WorldBuilder.Build(Stood, Intent());
        var untouched = built.Provenance.Played();
        var steps = built.Provenance.Steps.Count;
        foreach (var stage in StagedWorld.StagesOf(Stood)) StagedWorld.At(built, Stood, stage, wool: true);

        await Assert.That(built.World.ColumnsDifferingFrom(untouched)).IsEmpty();
        await Assert.That(built.Provenance.Steps.Count).IsEqualTo(steps);
    }

    [Test]
    public async Task The_surface_of_a_stage_is_the_ground_that_stood_then()
    {
        var built = WorldBuilder.Build(Stood, Intent());
        var (shapes, mesa, ground) = (StagedWorld.At(built, Stood, "shapes"), StagedWorld.At(built, Stood, "shape:mesa"), StagedWorld.At(built, Stood, BuildStages.Ground));

        await Assert.That((shapes.Surface[(25, 25)], shapes.Surface[(0, 0)])).IsEqualTo((10, 10));
        await Assert.That((mesa.Surface[(25, 25)], mesa.Surface[(0, 0)])).IsEqualTo((18, 10));
        await Assert.That(ground.Surface.OrderBy(column => column.Key).SequenceEqual(built.Surface.OrderBy(column => column.Key))).IsTrue();
        await Assert.That(shapes.Standing.PointOf(Intent().Spawns[0])).IsEqualTo(Intent().Spawns[0].Point);
        await Assert.That((shapes.SpawnX, shapes.SpawnY, shapes.SpawnZ)).IsEqualTo((0, 11, 0));
    }

    // A deck twenty courses over the plate, with a hill on the plate and one over the deck.
    private const string Decked =
        """
        {"layers": [
           { "id": "low", "base_y": 0, "layout":{"shapes":[
             {"id":"a","type":"rectangle","operation":"add","min_x":-20,"min_z":-20,"max_x":20,"max_z":20,"height":10}],"groups":[]} },
           { "id": "high", "base_y": 30, "layout":{"shapes":[
             {"id":"b","type":"rectangle","operation":"add","min_x":0,"min_z":-20,"max_x":20,"max_z":20,"height":4}],"groups":[]} }],
         "modifiers": [
           { "id": "hill", "op": "level", "top": 40, "inner": 1, "outer": 1,
             "mask": { "areas": [ { "type": "polygon", "vertices": [[4, -10], [14, -10], [14, 10], [4, 10]] } ], "mirror": false } } ]}
        """;

    [Test]
    public async Task Each_column_of_a_stage_names_the_layer_that_drew_it()
    {
        var before = StagedGround.After(Decked, "shapes").Columns.Where(run => run.Cell == (8, 0)).OrderBy(run => run.YFloor).ToList();
        var after = StagedGround.After(Decked, "modifier:hill").Columns.Where(run => run.Cell == (8, 0)).OrderBy(run => run.YFloor).ToList();

        await Assert.That(before.Select(run => (run.Layer, run.YFloor, run.YTop))).IsEquivalentTo(new[] { ("low", 0, 10), ("high", 30, 34) });
        await Assert.That(after.Select(run => (run.Layer, run.YFloor, run.YTop))).IsEquivalentTo(new[] { ("low", 0, 10), ("high", 30, 40) });
    }

    private const string HallUnderADeck =
        """
        {"layers": [
           { "id": "ground", "base_y": 0, "layout":{"shapes":[
             {"id":"land","type":"rectangle","operation":"add","min_x":-32,"min_z":-30,"max_x":32,"max_z":30,"height":12},
             {"id":"mesa","type":"rectangle","operation":"add","min_x":-24,"min_z":-20,"max_x":-12,"max_z":-8,"height":22,"height_mode":"level"},
             {"id":"hall","type":"polygon","operation":"enclose","floor":0,"height":4,"vertices":[[4,4],[16,4],[16,16],[4,16]]}],"groups":[]} },
           { "id": "deck", "base_y": 14, "layout":{"shapes":[
             {"id":"slab","type":"rectangle","operation":"add","min_x":-28,"min_z":-18,"max_x":-14,"max_z":-6,"height":3},
             {"id":"cover","type":"rectangle","operation":"add","min_x":2,"min_z":2,"max_x":14,"max_z":14,"height":3}],"groups":[]} }]}
        """;

    [Test]
    public async Task Every_block_of_the_last_move_is_on_a_layer_the_finished_ground_names_for_it()
    {
        var built = WorldBuilder.Build(HallUnderADeck, Intent());
        var last = StagedWorld.At(built, HallUnderADeck, SketchRasterizer.GroundHistory(HallUnderADeck)[^1].Name);
        var named = Layers(built.Columns!);
        var staged = Layers(last.Columns!);

        await Assert.That(SketchRasterizer.GroundHistory(HallUnderADeck).Select(move => move.Name)).Contains("shape:mesa").And.Contains("shape:hall roof");
        await Assert.That(staged.Select(block => block.Layer).Distinct()).Contains("ground").And.Contains("deck");
        await Assert.That(staged.Where(block => !named.Contains(block))).IsEmpty();

        static HashSet<(Column Cell, int Y, string Layer)> Layers(IEnumerable<ColumnSegment> runs) =>
            runs.SelectMany(run => Enumerable.Range(run.YFloor, run.YTop - run.YFloor).Select(y => (run.Cell, y, run.Layer))).ToHashSet();
    }

    [Test]
    public async Task A_build_a_refusal_ended_has_its_stages_up_to_that_one()
    {
        var built = WorldBuilder.Build(Hill, Intent()) with { Ended = new StageEnd(BuildStages.GamePieces, []) };

        await Assert.That(StagedWorld.StagesOf(Hill).Where(stage => StagedWorld.Reached(built, stage)))
            .IsEquivalentTo(StagedWorld.StagesOf(Hill).TakeWhile(stage => stage != BuildStages.Paint));
        await Assert.That(StagedWorld.Reached(built, "carve:tunnel")).IsFalse();
        await Assert.That(StagedWorld.At(built, Hill, "shapes").Ended).IsNull();
        await Assert.That(StagedWorld.At(built, Hill, BuildStages.GamePieces).Ended).IsEqualTo(built.Ended);
    }

    [Test]
    public async Task A_stage_the_map_does_not_have_is_refused()
    {
        await Assert.That(() => At(Hill, "modifier:river")).Throws<ArgumentException>();
        await Assert.That(() => At(Hill, "lofts")).Throws<ArgumentException>();
    }

    [Test]
    public async Task A_long_stage_name_runs_on_over_signs_side_by_side_and_is_kept_whole()
    {
        const string Stage = "7e the wool section carved: its inside, its two gates, the void gap and the voids beside the lane";
        var signs = StageCopyRecipe.Signs(9, Stage);

        await Assert.That(signs.Count).IsGreaterThan(1);
        await Assert.That(signs.All(sign => sign.Count is > 0 and <= 4)).IsTrue();
        var lines = signs.SelectMany(sign => sign).ToList();
        await Assert.That(lines[0].Text).IsEqualTo("stage 9");
        await Assert.That(lines.All(line => line.Text.Length <= StageCopyRecipe.SignLineLength)).IsTrue();
        await Assert.That(string.Join(" ", lines.Skip(1).Select(line => line.Text))).IsEqualTo(Stage);

        var built = At(Hill, "ground");
        var signZ = built.World.ChunkBounds!.Value.MaxZ + 2;
        var staged = StagedWorld.SideBySide([Stage], _ => StagedWorld.Stood.Of(built));
        var row = Enumerable.Range(-8, 17).Where(x => staged.World.GetBlock(x, 1, signZ).Id == Blocks.WallSign).ToList();
        await Assert.That(row.Count).IsEqualTo(signs.Count);
        await Assert.That(row.Max() - row.Min()).IsEqualTo(signs.Count - 1);
    }

    [Test]
    public async Task A_word_longer_than_a_line_is_cut_across_lines()
    {
        var lines = StageCopyRecipe.Signs(1, "abcdefghijklmnopqrstuvwxyz").SelectMany(sign => sign).Skip(1).ToList();

        await Assert.That(lines.Select(line => line.Text).ToList()).IsEquivalentTo(new[] { "abcdefghijklmno", "pqrstuvwxyz" });
    }
}
