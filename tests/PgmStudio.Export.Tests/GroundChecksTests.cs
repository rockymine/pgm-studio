using PgmStudio.Build.Builder;
using PgmStudio.Build.Lay;
using PgmStudio.Build;
using PgmStudio.Geom;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using PgmStudio.Build.Sketch;

using PgmStudio.Tests;

namespace PgmStudio.Export.Tests;

/// <summary>The ground station: every stage of a sketch ground's history is asked what it cut, where it lies,
/// and, at the last, whether the record and the columns agree.</summary>
public sealed class GroundChecksTests
{
    private static readonly HashSet<(int X, int Z)> NoSides = [];

    private static GroundMove Stage(string name, string kind, GroundHold hold = GroundHold.None,
                                   HashSet<(int X, int Z)>? sides = null,
                                   (int X, int Z, int Floor, int TopCourse)[]? removed = null,
                                   params (int X, int Z, int Floor, int TopCourse)[] spans) =>
        new(kind, name.Split(':') is [var word, var id] ? new PieceId(word, id, 0) : null) { Name = name, Courses = Spans(spans), Hold = hold, Sides = sides ?? NoSides, Removed = Spans(removed ?? []) };

    private static Dictionary<(int X, int Z), CourseSet> Spans((int X, int Z, int Floor, int TopCourse)[] spans) =>
        spans.ToDictionary(span => (span.X, span.Z), span => CourseSet.Span(span.Floor, span.TopCourse));

    private static GroundMove Drawn(params (int X, int Z, int Floor, int TopCourse)[] spans) =>
        Stage("shapes", GroundKinds.Shapes, spans: spans);

    /// <summary>Every finding the station raises over a history, the columns being those the history leaves
    /// unless <paramref name="columns"/> states others.</summary>
    private static List<Finding> Asked(IReadOnlyList<GroundMove> history, IReadOnlyList<ColumnSegment>? columns = null)
    {
        columns ??= [.. GroundStage.Replayed(history, [])[^1].Record!
            .Select(column => new ColumnSegment(column.Key.X, column.Key.Z, column.Value.Lowest, column.Value.Highest + 1, "ground"))];
        return [.. GroundStage.Replayed(history, columns).SelectMany(stage => Checks.Run(CheckStation.Ground, stage))];
    }

    // A hill, a pad, a road with lofted sides cut through the hill, a mesh for the land, a pit and noise over all.
    private const string Lofted = """
        {
          "setup": { "mirror_mode": "rot_180", "center": { "cx": 0, "cz": 0 } },
          "layers": [{ "id": "ground", "base_y": 0, "layout": {
            "shapes": [
              { "id": "hill", "type": "rectangle", "operation": "add", "min_x": 26, "min_z": -14, "max_x": 44, "max_z": 10, "height": 22, "floor": 0 },
              { "id": "pad", "type": "rectangle", "operation": "add", "height_mode": "level",
                "min_x": 60, "min_z": -40, "max_x": 64, "max_z": -36, "height": 6, "floor": 0 },
              { "id": "road", "type": "polyline", "operation": "add", "height_mode": "level", "radius": 1.5, "floor": 0,
                "vertices": [[10, -20], [24, -8], [34, 0], [44, -4], [58, 20]],
                "anchor_heights": [9, 10, 11, 12, 12], "stroke_seed": 11,
                "sides": { "left": { "setback": [4, 6], "rise": [2, 4] }, "right": { "setback": [3, 5], "rise": [-2, 3] } } },
              { "id": "land", "type": "polygon", "operation": "add", "floor": 0,
                "vertices": [[4, -60], [100, -60], [100, 60], [4, 60]], "points": [[70.5, 30.5, 20]] }
            ],
            "groups": [{ "id": "all", "shape_ids": ["hill", "pad", "road", "land"], "mirrors": true }] } }],
          "modifiers": [
            { "id": "pit", "op": "crater", "mask": { "areas": [ { "kind": "ellipse", "at": [70.5, 30.5], "rx": 12, "rz": 12 } ] },
              "floor": 3, "slope": 1 },
            { "id": "rough", "op": "noise", "mask": { "areas": [ { "kind": "board" } ] },
              "sizes": [ { "cell": 9, "octaves": 2, "rise": 6 } ], "seed": 7 }
          ]
        }
        """;

    [Test]
    public async Task The_three_ground_checks_are_registered_at_the_ground_station()
    {
        await Assert.That(Checks.At(CheckStation.Ground)).IsEquivalentTo(new[]
        {
            "GroundChecks.CutsOnlyWhatItReads", "GroundChecks.RecordAgreesWithColumns", "GroundChecks.StaysOnTheLand",
        }, TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_side_that_cuts_a_hill_and_a_pit_and_noise_over_a_mesh_raise_nothing()
    {
        var stages = SketchRasterizer.GroundStages(Lofted);
        var road = stages.Single(stage => stage.Step.Name == "shape:road");
        var pit = stages.Single(stage => stage.Step.Name == "modifier:pit");

        await Assert.That(road.Cut.Keys.Any(road.Step.Sides.Contains)).IsTrue();
        await Assert.That(pit.Cut.Values.Any(laid => laid.Any(by => by.Kind == GroundKinds.Mesh))).IsTrue();
        await Assert.That(BuildGround.OfSketch(Lofted).Raised!.Select(finding => finding.Message)).IsEmpty();
    }

    [Test]
    public async Task What_the_ground_station_raises_rides_into_the_built_world()
    {
        var ground = BuildGround.OfSketch(Lofted);
        var complaint = new Finding(GroundRules.OffTheLand, "stated", Severity.Complaint);
        var built = WorldBuilder.BuildOn(ground with { Raised = [complaint] }, new PgmStudio.Intent.MapIntent(),
                                         BuildOptions.OfSketch(Lofted) with { StopAfter = "ground" });

        await Assert.That(built.Declines).Contains(complaint);
    }

    [Test]
    public async Task A_modifier_that_cuts_a_held_shape_is_GS1_and_one_that_cuts_a_mesh_is_not()
    {
        var raised = Asked(
        [
            Drawn((0, 0, 0, 0), (1, 0, 0, 0)),
            Stage("shape:flat", GroundKinds.Place, hold: GroundHold.Place, spans: [(0, 0, 1, 9)]),
            Stage("shape:land", GroundKinds.Mesh, spans: [(1, 0, 1, 9)]),
            Stage("modifier:pit", GroundKinds.Modifier, removed: [(0, 0, 6, 9), (1, 0, 6, 9)]),
        ]);

        var finding = raised.Single();
        await Assert.That(finding.Rule).IsEqualTo(GroundRules.CutsUnread);
        await Assert.That(finding.Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(finding.Message).Contains("stage 'modifier:pit' cuts 1 column of the ground stage 'shape:flat' laid");
        await Assert.That(finding.Message).Contains("first at (0, 0) over courses 6 to 9");
        await Assert.That(finding.Subjects!).IsEquivalentTo(new[] { "pit", "flat" });
    }

    [Test]
    public async Task A_fix_reaching_held_lines_may_cut_a_line_but_never_a_place()
    {
        var reaching = Stage("fix single blocks on lines", GroundKinds.Fix, removed: [(0, 0, 8, 9), (1, 0, 8, 9)])
            with { Reach = GroundHold.Line };
        var raised = Asked(
        [
            Drawn((0, 0, 0, 0), (1, 0, 0, 0)),
            Stage("shape:flat", GroundKinds.Place, hold: GroundHold.Place, spans: [(0, 0, 1, 9)]),
            Stage("shape:crest", GroundKinds.Crest, hold: GroundHold.Line, spans: [(1, 0, 1, 9)]),
            reaching,
        ]);

        var finding = raised.Single();
        await Assert.That(finding.Rule).IsEqualTo(GroundRules.CutsUnread);
        await Assert.That(finding.Message).Contains("of the ground stage 'shape:flat' laid");
    }

    [Test]
    public async Task A_side_that_cuts_another_standing_shape_is_GS1_and_an_outline_that_does_is_not()
    {
        var raised = Asked(
        [
            Drawn((0, 0, 0, 0), (1, 0, 0, 0), (2, 0, 0, 12)),
            Stage("shape:flat", GroundKinds.Place, hold: GroundHold.Place, spans: [(0, 0, 1, 9), (1, 0, 1, 9)]),
            Stage("shape:road", GroundKinds.Road, hold: GroundHold.Line, sides: [(1, 0), (2, 0)],
                  removed: [(0, 0, 5, 9), (1, 0, 7, 9), (2, 0, 8, 12)]),
        ]);

        var finding = raised.Single();
        await Assert.That(finding.Rule).IsEqualTo(GroundRules.CutsUnread);
        await Assert.That(finding.Message).Contains("stage 'shape:road' cuts 1 column of the ground stage 'shape:flat' laid");
        await Assert.That(finding.Message).Contains("first at (1, 0)");
    }

    [Test]
    public async Task A_mesh_that_cuts_is_GS1()
    {
        var raised = Asked(
        [
            Drawn((0, 0, 0, 12)),
            Stage("shape:land", GroundKinds.Mesh, removed: [(0, 0, 9, 12)]),
        ]);

        await Assert.That(raised.Single().Rule).IsEqualTo(GroundRules.CutsUnread);
        await Assert.That(raised.Single().Message).Contains("stage 'shape:land' cuts 1 column of the ground stage 'shapes' laid");
    }

    [Test]
    public async Task A_column_that_does_not_span_what_the_record_leaves_is_GS2_with_its_coordinates()
    {
        GroundMove[] history =
        [
            Drawn((0, 0, 0, 0), (1, 0, 0, 0)),
            Stage("shape:flat", GroundKinds.Place, hold: GroundHold.Place, spans: [(0, 0, 1, 9), (1, 0, 1, 9)]),
        ];
        var raised = Asked(history, [new ColumnSegment(0, 0, 0, 10, "ground"), new ColumnSegment(1, 0, 0, 8, "ground")]);

        var finding = raised.Single();
        await Assert.That(finding.Rule).IsEqualTo(GroundRules.RecordDisagrees);
        await Assert.That(finding.Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(finding.Message).Contains("1 column of the built ground does not stand where the record");
        await Assert.That(finding.Message).Contains("first at (1, 0): the ground has its top course at y 7 and the record its top course at y 9");
        await Assert.That(Asked(history)).IsEmpty();
    }

    [Test]
    public async Task A_stage_that_moves_a_column_the_drawn_shapes_do_not_cover_is_GS3()
    {
        var raised = Asked(
        [
            Drawn((0, 0, 0, 0)),
            Stage("shape:road", GroundKinds.Road, hold: GroundHold.Line, spans: [(0, 0, 1, 9), (5, 7, 0, 9)]),
        ]);

        var finding = raised.Single();
        await Assert.That(finding.Rule).IsEqualTo(GroundRules.OffTheLand);
        await Assert.That(finding.Severity).IsEqualTo(Severity.Complaint);
        await Assert.That(finding.Message).Contains("stage 'shape:road' moves 1 column the drawn shapes do not cover, first at (5, 7) over courses 0 to 9");
    }
}
