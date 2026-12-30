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
        [ModifierOps.Tunnel] = """{"cover":1}""",
    };

    /// <summary>The fields read by the build of the piece and not by the ground or the space cut.</summary>
    private static readonly string[] ReadLater = ["dress", "ladder"];

    public static IEnumerable<string> Operations() => ModifierOps.All;

    [Test, MethodDataSource(nameof(Operations))]
    public async Task An_operation_reads_the_fields_it_is_said_to_read_and_no_other(string op)
    {
        var plain = Made(op, null, null);
        string[] later = op is ModifierOps.Shaft or ModifierOps.Chamber ? [.. ReadLater, "seed"] : ReadLater;
        var read = ModifierFields.Own.Keys.Except(later)
            .Where(field => Trials(field).Any(value => Made(op, field, value) != plain));

        await Assert.That(read).IsEquivalentTo(ModifierFields.ReadBy(op).Except(later));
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

    [Test]
    [Arguments("butte", "ellipse", null)]
    [Arguments("spire", "ellipse", null)]
    [Arguments("ridge", "polyline", null)]
    [Arguments("profile", "polyline", null)]
    [Arguments("chamber", "ellipse", null)]
    [Arguments("lumps", "ellipse", "rough")]
    [Arguments("mound", "ellipse", "rough")]
    [Arguments("noise", "ellipse", "rough")]
    [Arguments("canyon", "polyline", "rough")]
    public async Task A_rough_edge_is_taken_by_the_operations_that_read_one_and_refused_by_the_rest(string op, string type, string? field)
    {
        var area = type == "polyline" ? """{"type":"polyline","vertices":[[0,0],[9,0]],"radius":20,"rough":{"cell":2.5,"share":0.5}}"""
            : """{"type":"ellipse","center_x":0,"center_z":0,"radius":20,"rough":{"cell":2.5,"share":0.5}}""";
        var findings = SketchLayoutCheck.Check(Masked(area, op), LayoutReading.Document).Where(found => found.Field?.StartsWith("modifiers") == true);

        await Assert.That(findings.Select(found => (found.Severity, found.Field)).Distinct())
            .IsEquivalentTo(field is null ? [] : new[] { ((Severity?)Severity.Refusal, (string?)$"modifiers[0].mask.areas[1].{field}") });
    }

    [Test]
    [Arguments("""{"cell":1,"share":0.2}""", "cell")]
    [Arguments("""{"cell":8,"share":0.6}""", "share")]
    [Arguments("""{"cell":null,"share":0.2}""", "cell")]
    public async Task A_rough_edge_of_a_butte_out_of_range_is_refused_by_its_field(string rough, string field)
    {
        var area = """{"type":"ellipse","center_x":0,"center_z":0,"radius":20,"rough":""" + rough + "}";
        var finding = SketchLayoutCheck.Check(Masked(area, "butte"), LayoutReading.Document).Single(found => found.Severity == Severity.Refusal);

        await Assert.That(finding.Field).IsEqualTo($"modifiers[0].mask.areas[1].rough.{field}");
    }

    [Test]
    [Arguments(ModifierOps.Butte)]
    [Arguments(ModifierOps.Spire)]
    [Arguments(ModifierOps.Ridge)]
    [Arguments(ModifierOps.Chamber)]
    public async Task A_rough_edge_moves_the_ground_by_its_share_its_cell_and_its_seed(string op)
    {
        string Rough(string rough) => Made(op, "mask",
            $$"""{"mirror":false,"areas":[{"type":"ellipse","center_x":20,"center_z":20,"radius":10,"rough":{{rough}}}]}""");
        var straight = Rough("null");

        await Assert.That(Rough("""{"cell":8,"share":0,"seed":3}""")).IsEqualTo(straight);
        await Assert.That(new[] { straight, Rough("""{"cell":8,"share":0.3,"seed":3}"""), Rough("""{"cell":8,"share":0.3,"seed":4}"""),
            Rough("""{"cell":4,"share":0.3,"seed":3}"""), Rough("""{"cell":8,"share":0.15,"seed":3}""") }.Distinct().Count()).IsEqualTo(5);
    }

    [Test]
    [Arguments("""{"cell":1,"share":0.2}""", "modifiers[0].rough.cell")]
    [Arguments("""{"cell":4,"share":0.51}""", "modifiers[0].rough.share")]
    [Arguments("""{"cell":4}""", "modifiers[0].rough.share")]
    public async Task The_rough_edge_of_lumps_out_of_range_is_refused_by_its_field(string rough, string field)
    {
        var layout = """{"layers":[],"modifiers":[{"id":"it","op":"lumps","mask":{"areas":[]},"rough":""" + rough + "}]}";
        var finding = SketchLayoutCheck.Check(layout, LayoutReading.Document).Single(found => found.Severity == Severity.Refusal);

        await Assert.That(finding.Field).IsEqualTo(field);
    }

    [Test]
    public async Task A_seed_is_read_only_by_an_operation_with_noise_of_its_own()
    {
        var unread = UnreadFields.OfModifiers("""{"layers":[],"modifiers":[{"id":"a","op":"butte","seed":3},{"id":"b","op":"mound","seed":3},{"id":"c","op":"noise","seed":3}]}""");

        await Assert.That(unread.Select(finding => finding.Field!)).IsEquivalentTo(["modifiers[0].seed", "modifiers[1].seed"]);
    }

    private static string Masked(string area, string op = "noise") =>
        $$"""{"layers":[],"modifiers":[{"id":"it","op":"{{op}}","mask":{"areas":[{"type":"board"},{{area}}]} }]}""";

    private static string[] Trials(string field) => field switch
    {
        "mode" => ["\"lift\"", "\"cut\""],
        "brush" => ["\"boulder\"", "\"tube\""],
        "count" => ["3"],
        "seed" => ["5"],
        "rough" => ["""{"cell":4,"share":0.4,"seed":2}"""],
        "side" => ["-1", "1"],
        "sizes" => ["""[{"cell":5,"octaves":1,"rise":4}]"""],
        "steps" => ["""[{"start":1,"end":3,"rise":9}]"""],
        "across" or "heights" => ["[9,12]"],
        "stretch" => ["[0.2,0.3]"],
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
            {"layers":[{"id":"ground","base_y":0,"layout":{"groups":[],"shapes":[
              {"id":"board","type":"rectangle","operation":"add","min_x":0,"min_z":0,"max_x":40,"max_z":40,"height":20}]} }],
             "modifiers":[{"id":"rough","op":"noise","sizes":[{"cell":14,"octaves":2,"rise":7}],"mask":{"areas":[{"type":"board"}]} },
              {{stated.ToJsonString()}}]}
            """)!;
        return string.Join(";", StagedGround.After(layout.ToJson(), SketchRasterizer.GroundHistory(layout.ToJson()).TakeWhile(move => move.Kind != GroundKinds.Fix).Count()).Columns.Select(column => $"{column.X},{column.Z},{column.YTop}"))
            + string.Join(";", SketchRasterizer.WaterOf(layout.ToJson()).Select(column => $"{column.Key} {column.Value.Surface}"));
    }
}
