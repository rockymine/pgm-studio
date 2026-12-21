using PgmStudio.World;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Pgm.Tests.Sketch;

/// <summary>The kind of thing each stage of a sketch ground's history is.</summary>
public sealed class GroundLayingTests
{
    private static SketchShape Line(SketchSides? sides = null) => new() { Id = "line", Type = ShapeKinds.Polyline, Sides = sides };

    [Test]
    public async Task A_polyline_is_a_crest_a_road_or_a_cliff_as_its_sides_make_it()
    {
        await Assert.That(GroundLaying.Of(Line())).IsEqualTo(BuildStepKinds.Crest);
        await Assert.That(GroundLaying.Of(Line(new SketchSides { Left = new SketchSide() }))).IsEqualTo(BuildStepKinds.Road);
        await Assert.That(GroundLaying.Of(Line(new SketchSides { Left = new SketchSide(), Right = new SketchSide { Dramatic = true } })))
            .IsEqualTo(BuildStepKinds.Cliff);
    }

    [Test]
    public async Task An_override_is_an_override_whatever_else_it_is()
    {
        var shape = Line();
        shape.Override = true;
        await Assert.That(GroundLaying.Of(shape)).IsEqualTo(BuildStepKinds.Override);
    }

    [Test]
    public async Task A_level_polygon_is_a_place()
    {
        var shape = new SketchShape { Id = "flat", Type = "rectangle", HeightMode = HeightModes.Level };
        await Assert.That(GroundLaying.Of(shape)).IsEqualTo(BuildStepKinds.Place);
    }

    [Test]
    public async Task Every_stage_of_a_history_has_a_kind()
    {
        const string layout = """
            {"setup":{"mirror_mode":"none","center":{"cx":0,"cz":0}},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
              {"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":10},
              {"id":"mesa","type":"rectangle","operation":"add","height_mode":"level","min_x":20,"min_z":20,"max_x":30,"max_z":30,"height":18}],
             "groups":[]} }],
             "modifiers": [
               { "id": "hill", "op": "level", "top": 30, "inner": 1, "outer": 1,
                 "mask": { "areas": [ { "kind": "polygon", "points": [[-10, -20], [10, -20], [10, 20], [-10, 20]] } ], "mirror": false } } ]}
            """;
        var layings = SketchRasterizer.GroundHistory(layout).ToDictionary(step => step.Stage, step => step.Kind);

        await Assert.That(layings.Keys.ToList())
            .IsEquivalentTo(SketchRasterizer.GroundHistory(layout).Select(made => made.Stage).ToList());
        await Assert.That(layings["shapes"]).IsEqualTo(BuildStepKinds.Shapes);
        await Assert.That(layings["shape mesa"]).IsEqualTo(BuildStepKinds.Place);
        await Assert.That(layings["modifier hill"]).IsEqualTo(BuildStepKinds.Modifier);
        await Assert.That(layings.Where(laying => StageNames.Is(laying.Key, StageNames.Fix))
            .All(laying => laying.Value == BuildStepKinds.Fix)).IsTrue();
    }
}
