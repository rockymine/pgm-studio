using System.Text.Json;
using System.Text.Json.Nodes;
using PgmStudio.Build.Brushes;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Sketch;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

/// <summary>The fields each operation is said to read, held against the ground and the space it makes with and without them.</summary>
public sealed class ModifierFieldsTests
{
    private const string Line = """{"kind":"line","points":[[6,20],[34,24]],"width":12}""";
    private const string Bore = """{"kind":"line","points":[[4,20],[20,22,24],[36,24]],"width":5}""";
    private const string Rings = """{"kind":"ellipse","at":[15,20],"rx":10,"rz":9},{"kind":"ellipse","at":[25,20],"rx":10,"rz":9}""";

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
             "modifiers":[{"id":"rough","op":"noise","sizes":[{"cell":14,"octaves":2,"rise":7}],"mask":{"areas":[{"kind":"board"}]} },
              {{stated.ToJsonString()}}]}
            """)!;
        return string.Join(";", SketchRasterizer.RasterizeColumns(layout.ToJson()).Select(column => $"{column.X},{column.Z},{column.YTop}"))
            + string.Join(";", SketchRasterizer.WaterOf(layout.ToJson()).Select(column => $"{column.Key} {column.Value.Surface}"));
    }
}
