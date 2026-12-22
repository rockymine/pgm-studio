using PgmStudio.Build.Lay;
using PgmStudio.Build.Render;
using System.Text.Json.Nodes;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Pgm.Tests.Sketch;

/// <summary>The fixes run over a sketch ground once its stages have laid it: each a stage of the history after the
/// modifiers, moving only ground nobody holds.</summary>
public sealed class GroundFixesTests
{
    // A level pad, a road with lofted sides, the land a mesh, and noise over the whole board.
    private static string Board(string extra = "", string mirror = "none") => $$"""
    {
      "setup": { "mirror_mode": "{{mirror}}", "center": { "cx": 0, "cz": 0 } },
      "layers": [{ "id": "ground", "base_y": 0, "layout": { "shapes": [
        { "id": "pad", "type": "rectangle", "operation": "add", "height_mode": "level",
          "min_x": 60, "min_z": -40, "max_x": 64, "max_z": -36, "height": 6, "floor": 0 },
        { "id": "road", "type": "polyline", "operation": "add", "height_mode": "level", "radius": 1.5, "floor": 0,
          "vertices": [[10, -20], [24, -8], [34, 0], [44, -4], [58, 20]],
          "anchor_heights": [9, 10, 11, 12, 12], "stroke_seed": 11,
          "sides": { "left": { "setback": [4, 6], "rise": [2, 4] }, "right": { "setback": [3, 5], "rise": [1, 3] } } },
        { "id": "land", "type": "polygon", "operation": "add", "floor": 0,
          "vertices": [[-30, -60], [100, -60], [100, 60], [-30, 60]], "points": [[70.5, 30.5, 20], [0.5, -40.5, 4]] }
      ], "groups": [] } }],
      "modifiers": [
        { "id": "rough", "op": "noise", "mask": { "areas": [ { "kind": "board" } ] },
          "sizes": [ { "cell": 3, "octaves": 1, "rise": 3 } ], "seed": 7 }
      ]{{extra}}
    }
    """;

    private static Dictionary<(int X, int Z), int> Tops(string layoutJson)
    {
        var tops = new Dictionary<(int X, int Z), int>();
        foreach (var column in SketchRasterizer.RasterizeColumns(layoutJson))
            if (!tops.TryGetValue(column.Cell, out var held) || column.YTop > held) tops[column.Cell] = column.YTop;
        return tops;
    }

    private static int SingleBlocksOf(Dictionary<(int X, int Z), int> tops)
        => GroundArtefacts.Find(tops).Count(artefact => artefact.Kind is GroundArtefactKind.Hole
            or GroundArtefactKind.LoneBlock or GroundArtefactKind.SpurTip or GroundArtefactKind.Indent);

    [Test]
    public async Task Every_fix_is_a_stage_of_the_history_after_the_modifiers()
    {
        var stages = SketchRasterizer.GroundHistory(Board()).Select(made => made.Name).ToList();
        await Assert.That(stages[^GroundFixes.Count..]).IsEquivalentTo(GroundFixes.Stages);
        await Assert.That(stages.IndexOf("modifier:rough")).IsLessThan(stages.IndexOf(GroundFixes.Stages[0]));
        await Assert.That(SketchRasterizer.GroundStages(Board()).Where(stage => stage.Step.Kind == GroundKinds.Fix).Count())
            .IsEqualTo(GroundFixes.Count);
    }

    [Test]
    public async Task The_fixes_even_single_blocks_the_stages_left()
    {
        var before = SingleBlocksOf(Tops(Board(""", "fixes": 0""")));
        var after = SingleBlocksOf(Tops(Board()));
        await Assert.That(before).IsGreaterThan(10);
        await Assert.That(after).IsLessThan(before / 2);
        var moved = SketchRasterizer.GroundHistory(Board()).Single(made => made.Name == GroundFixes.Stages[0]).Courses;
        await Assert.That(moved.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task A_fix_never_moves_a_held_shape()
    {
        var moved = SketchRasterizer.GroundHistory(Board()).Single(made => made.Name == GroundFixes.Stages[0]).Courses;
        var pad = moved.Keys.Where(cell => cell.X is >= 60 and <= 64 && cell.Z is >= -40 and <= -36);
        await Assert.That(pad).IsEmpty();

        var withFix = Tops(Board());
        var withoutFix = Tops(Board(""", "fixes": 0"""));
        foreach (var cell in withFix.Keys.Where(cell => cell.X is >= 60 and <= 64 && cell.Z is >= -40 and <= -36))
            await Assert.That(withFix[cell]).IsEqualTo(withoutFix[cell]);
    }

    [Test]
    public async Task A_stage_cut_before_the_fixes_states_how_many_run()
    {
        var atModifier = JsonNode.Parse(SketchSteps.Through(Board(), "modifier:rough"))!.AsObject();
        await Assert.That(atModifier["fixes"]!.GetValue<int>()).IsEqualTo(0);

        var atLastFix = JsonNode.Parse(SketchSteps.Through(Board(), GroundFixes.Stages[^1]))!.AsObject();
        await Assert.That(atLastFix.ContainsKey("fixes")).IsFalse();

        var stopped = Tops(SketchSteps.Through(Board(), "modifier:rough"));
        await Assert.That(stopped).IsEquivalentTo(Tops(Board(""", "fixes": 0""")));
    }

    [Test]
    public async Task On_a_mirrored_board_every_column_the_fixes_leave_stands_as_its_image_does()
    {
        var tops = Tops(Board(mirror: "rot_180"));
        var differing = tops.Count(entry => tops.TryGetValue(new Fold(FoldMode.Rot180).ImageCell(entry.Key.X, entry.Key.Z, 1), out var image)
                                            && image != entry.Value);
        await Assert.That(differing).IsEqualTo(0);
        var moved = SketchRasterizer.GroundHistory(Board(mirror: "rot_180")).Single(made => made.Name == GroundFixes.Stages[0]).Courses;
        await Assert.That(moved.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task A_standing_line_holds_as_a_line_and_a_level_pad_as_a_place()
    {
        var history = SketchRasterizer.GroundStages(Board()).Select(stage => stage.Step).ToList();
        await Assert.That(history.Single(stage => stage.Name == "shape:road").Hold).IsEqualTo(GroundHold.Line);
        await Assert.That(history.Single(stage => stage.Name == "shape:pad").Hold).IsEqualTo(GroundHold.Place);
    }

    [Test]
    public async Task No_fix_moves_a_held_place_and_only_the_last_reaches_a_held_line()
    {
        var history = SketchRasterizer.GroundStages(Board()).Select(stage => stage.Step).ToList();
        var pad = history.Single(stage => stage.Name == "shape:pad").Courses.Keys.ToHashSet();
        var road = history.Single(stage => stage.Name == "shape:road");
        var band = road.Courses.Keys.Where(cell => !road.Sides.Contains(cell)).ToHashSet();
        var fixes = history.Where(stage => stage.Kind == GroundKinds.Fix).ToList();
        foreach (var fix in fixes)
        {
            await Assert.That(fix.Courses.Keys.Any(pad.Contains)).IsFalse();
            if (fix.Reach == GroundHold.None) await Assert.That(fix.Courses.Keys.Any(band.Contains)).IsFalse();
        }
        await Assert.That(fixes[^1].Reach).IsEqualTo(GroundHold.Line);
        await Assert.That(fixes.Take(fixes.Count - 1).All(fix => fix.Reach == GroundHold.None)).IsTrue();
    }

    [Test]
    public async Task Every_stage_cuts_only_ground_it_may_cut()
    {
        foreach (var stage in SketchRasterizer.GroundStages(Board()))
            foreach (var (cell, laidBy) in stage.Cut)
                foreach (var laid in laidBy)
                    await Assert.That(stage.Reads(laid, cell)).IsTrue();
    }
}
