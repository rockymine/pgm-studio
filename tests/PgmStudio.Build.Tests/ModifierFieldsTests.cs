using System.Text.Json;
using System.Text.Json.Nodes;
using PgmStudio.Build.Brushes;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Lay;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

/// <summary>The fields each operation is said to read, held against the ground and the space it makes with and without them.</summary>
public sealed class ModifierFieldsTests
{
    private const string Line = """{"type":"polyline","vertices":[[6,20],[34,24]],"radius":6}""";
    private const string Bore = """{"type":"polyline","vertices":[[4,20],[20,22,24],[36,24]],"radius":2.5}""";
    private const string Rings = """{"type":"ellipse","center_x":15, "center_z":20,"radius":10,"radius_z":9},{"type":"ellipse","center_x":25, "center_z":20,"radius":10,"radius_z":9}""";

    /// <summary>What a field needs beside it before it can show.</summary>
    private static readonly Dictionary<string, string> Beside = new()
    {
        [ModifierOps.Scarp] = """{"talus":5}""",
        [ModifierOps.Profile] = """{"talus":3}""",
        [ModifierOps.Tunnel] = """{"weave":3,"weave_waves":[9,14],"undulation":4,"cover":1,"brush":"tube"}""",
    };

    /// <summary>The fields read by the build of the piece and not by the ground or the space cut.</summary>
    private static readonly string[] ReadLater = ["dress", "ladder", "bed_material"];

    public static IEnumerable<string> Operations() => ModifierOps.All;

    [Test, MethodDataSource(nameof(Operations))]
    public async Task An_operation_reads_the_fields_it_is_said_to_read_and_no_other(string op)
    {
        var plain = Made(op, null, null);
        var read = ModifierFields.Own.Keys.Except(ReadLater)
            .Where(field => Trials(field).Any(value => Made(op, field, value) != plain));

        await Assert.That(read).IsEquivalentTo(ModifierFields.ReadBy(op).Except(ReadLater));
    }

    [Test]
    public async Task A_field_its_operation_does_not_read_is_named_with_the_ones_it_does()
    {
        var finding = UnreadFields.OfModifiers("""{"layers":[],"modifiers":[{"id":"pit","op":"crater","depth":3,"floor":4}]}""").Single();

        await Assert.That((finding.Rule, finding.Severity, finding.Field))
            .IsEqualTo((RequestRules.Unread, (Severity?)Severity.Complaint, "modifiers[0].depth"));
        await Assert.That(finding.Message).Contains("slope");
    }

    [Test]
    [Arguments("""{"type":"line","vertices":[[0,0],[9,0]],"radius":3}""", SketchRules.NamesNothing, "type")]
    [Arguments("""{"kind":"ellipse","at":[0,0],"rx":4}""", SketchRules.NamesNothing, "type")]
    [Arguments("""{"type":"point","vertices":[[0,0]]}""", SketchRules.NamesNothing, "type")]
    [Arguments("""{"type":"ellipse","center_x":0,"radius":4}""", SketchRules.DrawsNothing, "center_z")]
    [Arguments("""{"type":"polyline","vertices":[[0,0],[9,0]]}""", SketchRules.DrawsNothing, "radius")]
    [Arguments("""{"type":"polygon","vertices":[[0,0,5],[9,0,5],[9,9,5]]}""", SketchRules.DrawsNothing, "vertices")]
    [Arguments("""{"type":"rectangle","min_x":0,"min_z":0,"max_x":1e999,"max_z":4}""", SketchRules.DrawsNothing, "max_x")]
    public async Task A_mask_area_that_draws_nothing_is_refused_by_its_field(string area, string rule, string field)
    {
        var finding = SketchLayoutCheck.Check(Masked(area), LayoutReading.Document).Single(found => found.Severity == Severity.Refusal);

        await Assert.That((finding.Rule, finding.Field)).IsEqualTo((rule, $"modifiers[0].mask.areas[1].{field}"));
        await Assert.That(finding.Message).Contains("area of modifier 'it'");
    }

    [Test]
    [Arguments("""{"type":"polyline","vertices":[[0,0,8],[9,0,12]],"radius":3}""")]
    [Arguments("""{"type":"rectangle","min_x":0,"min_z":0,"max_x":9,"max_z":4}""")]
    [Arguments("""{"type":"polygon","vertices":[[0,0],[9,0],[9,9]],"controls":{"0":{"out":[4,-3]}}}""")]
    public async Task A_mask_area_that_draws_is_taken(string area) =>
        await Assert.That(SketchLayoutCheck.Check(Masked(area), LayoutReading.Document).Where(found => found.Field?.StartsWith("modifiers") == true)).IsEmpty();

    [Test]
    [Arguments("""{"id":"s","type":"ellipse","center_x":1e999,"center_z":0,"radius":4,"height":3}""", "center_x")]
    [Arguments("""{"id":"s","type":"polygon","vertices":[[0,0],[9,0],[9,1e999]],"height":3}""", "vertices")]
    public async Task A_ground_shape_with_a_number_that_is_not_finite_is_refused(string shape, string field)
    {
        var finding = SketchLayoutCheck.Check($$"""{"layers":[{"id":"ground","layout":{"shapes":[{{shape}}],"groups":[]} }]}""").Single();

        await Assert.That((finding.Rule, finding.Severity, finding.Field))
            .IsEqualTo((SketchRules.DrawsNothing, (Severity?)Severity.Refusal, $"layers[0].layout.shapes[0].{field}"));
    }

    private static string Masked(string area) =>
        $$"""{"layers":[],"modifiers":[{"id":"it","op":"noise","mask":{"areas":[{"type":"board"},{{area}}]} }]}""";

    private static string[] Trials(string field) => field switch
    {
        "mode" => ["\"lift\"", "\"cut\""],
        "brush" => ["\"boulder\""],
        "level_mouths" => ["true"],
        "count" => ["3"],
        "side" => ["-1", "1"],
        "sizes" => ["""[{"cell":5,"octaves":1,"rise":4}]"""],
        "steps" => ["""[{"start":1,"end":3,"rise":9}]"""],
        "across" or "heights" => ["[9,12]"],
        "stretch" => ["[0.2,0.3]"],
        "weave_waves" => ["[6]"],
        _ => ["0.2", "3", "14"],
    };

    private static string Made(string op, string? field, string? value)
    {
        var line = op is ModifierOps.Ridge or ModifierOps.Scarp or ModifierOps.Canyon or ModifierOps.Profile or ModifierOps.Road
            or ModifierOps.River;
        var stated = JsonNode.Parse(Beside.GetValueOrDefault(op, "{}"))!.AsObject();
        stated["id"] = "it";
        stated["op"] = op;
        stated["mask"] = JsonNode.Parse($$"""{"mirror":false,"areas":[{{(op == ModifierOps.Tunnel ? Bore : line ? Line : Rings)}}]}""");
        if (field is not null) stated[field] = JsonNode.Parse(value!);

        if (ModifierOps.Carves(op))
        {
            var carved = new JsonObject { ["layers"] = new JsonArray(), ["modifiers"] = new JsonArray(stated) };
            var carve = (CarveSpec)CarveReader.Of(carved.ToJsonString())[0].Settings!;
            var air = Carves.Cut(carve, [.. carve.Areas.Select(area => area.Drawn)], new CarveGround((x, z) => 40 + x / 4));
            return string.Join(";", air.Select(place => place.ToString()).Order(StringComparer.Ordinal));
        }
        var layout = SketchLayout.Parse($$"""
            {"fixes":0,"layers":[{"id":"ground","base_y":0,"layout":{"groups":[],"shapes":[
              {"id":"board","type":"rectangle","operation":"add","min_x":0,"min_z":0,"max_x":40,"max_z":40,"height":20}]} }],
             "modifiers":[{"id":"rough","op":"noise","sizes":[{"cell":14,"octaves":2,"rise":7}],"mask":{"areas":[{"type":"board"}]} },
              {{stated.ToJsonString()}}]}
            """)!;
        return string.Join(";", SketchRasterizer.RasterizeColumns(layout.ToJson()).Select(column => $"{column.X},{column.Z},{column.YTop}"))
            + string.Join(";", SketchRasterizer.WaterOf(layout.ToJson()).Select(column => $"{column.Key} {column.Value.Surface}"));
    }
}
