using System.Text.Json.Nodes;
using LinqToDB.Data;
using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0156</c> splits every stored house style into a form and a paint, in documents and in the library.</summary>
[NotInParallel]
public sealed class HousesAreAFormAndAPaintMigrationTests
{
    private const string Brick = """{"foundation":{"plate":{"stack":{"bands":[{"material":{"kind":"solid","id":1},"thickness":1}]},"extent":1}},"wall":{"stack":{"bands":[{"material":{"kind":"solid","id":45},"thickness":1}]},"extent":5}}""";

    [Test]
    public async Task A_style_on_a_map_becomes_a_form_and_the_paint_of_its_parts()
    {
        var layout = await Carried("sketch_layout_json",
            $$$"""{"roomStyles":{"wool":{{{Brick}}},"spawn":null},"dressing":{"styles":{"mill":{"kind":"house","shell":{{{Brick}}}},"oak":{"kind":"tree"}},"props":[{"kind":"house","id":"a","style":"mill"},{"kind":"tree","id":"b","style":"oak"}]}}""");

        var wool = layout["roomStyles"]!["wool"]!;
        await Assert.That(wool["style"]!["storeys"]![0]!["clear"]!.GetValue<int>()).IsEqualTo(5);
        await Assert.That(wool["style"]!["wall"]).IsNull();
        await Assert.That(Laid(wool["paint"], "wall")).IsEqualTo(45);
        await Assert.That(layout["roomStyles"]!.AsObject().ContainsKey("spawn") && layout["roomStyles"]!["spawn"] is null).IsTrue();

        var dressing = layout["dressing"]!;
        await Assert.That(JsonNode.DeepEquals(dressing["styles"]!["mill"]!["shell"], wool["style"])).IsTrue();
        await Assert.That(JsonNode.DeepEquals(dressing["paints"]!["mill"], wool["paint"])).IsTrue();
        await Assert.That(dressing["paints"]!.AsObject().Count).IsEqualTo(1);
        await Assert.That((string?)dressing["props"]![0]!["paint"]).IsEqualTo("mill");
        await Assert.That(dressing["props"]![1]!["paint"]).IsNull();
    }

    [Test]
    public async Task Windows_held_to_one_block_of_a_striped_wall_stand_two_stripes_apart()
    {
        const string style = """{"wall":{"stack":{"bands":[{"material":{"kind":"wallRun","runs":[{"material":{"kind":"solid","id":17},"length":2},{"material":{"kind":"solid","id":5},"length":2}]},"thickness":5}]},"extent":5},"windows":{"form":"pane","hostBlock":5,"hostData":0,"sill":2,"width":2,"height":2,"spacing":1}}""";
        var layout = await Carried("sketch_layout_json", $$$"""{"roomStyles":{"wool":{{{style}}}}}""");

        await Assert.That(layout["roomStyles"]!["wool"]!["style"]!["storeys"]![0]!["windows"]!["spacing"]!.GetValue<int>()).IsEqualTo(6);
    }

    [Test]
    public async Task A_bay_without_a_post_is_painted_as_the_wall()
    {
        const string style = """{"wall":{"stack":{"bands":[{"material":{"kind":"solid","id":45},"thickness":1}]},"extent":5},"post":null,"storeys":[{"clear":5,"bays":{"period":3,"post":null}}]}""";
        var paint = (await Carried("sketch_layout_json", $$$"""{"roomStyles":{"wool":{{{style}}}}}"""))["roomStyles"]!["wool"]!["paint"];

        await Assert.That(Laid(paint, "bay")).IsEqualTo(45);
    }

    [Test]
    public async Task Fence_windows_on_one_storey_leave_the_glass_of_the_next()
    {
        const string style = """{"windows":{"form":"pane","block":102},"storeys":[{"clear":3,"windows":{"form":"pane","block":188}},{"clear":3}]}""";
        var paint = (await Carried("sketch_layout_json", $$$"""{"roomStyles":{"wool":{{{style}}}}}"""))["roomStyles"]!["wool"]!["paint"]!;
        var blocks = paint.AsArray().Where(rule => rule!["masks"]![0]!["parts"]!.AsArray().Any(part => (string?)part == "window")).Select(rule => rule!.ToJsonString());

        await Assert.That(string.Concat(blocks)).Contains("188").And.Contains("102");
    }

    [Test]
    public async Task An_arch_and_its_fill_of_one_block_leave_the_glass_of_the_door()
    {
        const string style = """{"doorway":{"door":"stainedGlass","width":3,"head":{"form":"arched","block":109,"fill":"solid","fillBlock":98}}}""";
        var paint = (await Carried("sketch_layout_json", $$$"""{"roomStyles":{"wool":{{{style}}}}}"""))["roomStyles"]!["wool"]!["paint"]!;
        var doors = paint.AsArray().Where(rule => rule!["masks"]![0]!["parts"]!.AsArray().Any(part => (string?)part == "door")).ToList();

        await Assert.That(doors.Count).IsGreaterThan(0);
        await Assert.That(doors.All(rule => rule!["masks"]!.AsArray().Count == 2)).IsTrue();
    }

    [Test]
    public async Task A_word_stored_as_its_number_is_written_out()
    {
        const string style = """{"roof":{"form":2,"gableWindows":{"form":3}},"front":1,"windows":{"form":5},"doorway":{"door":5,"head":{"form":1,"fill":1}}}""";
        var form = (await Carried("sketch_layout_json", $$$"""{"roomStyles":{"wool":{{{style}}}}}"""))["roomStyles"]!["wool"]!["style"]!;

        await Assert.That((string?)form["roof"]!["form"]).IsEqualTo("hip");
        await Assert.That((string?)form["roof"]!["gableWindows"]!["form"]).IsEqualTo("pane");
        await Assert.That((string?)form["front"]).IsEqualTo("south");
        await Assert.That((string?)form["storeys"]![0]!["windows"]!["form"]).IsEqualTo("arched");
        await Assert.That((string?)form["doorway"]!["door"]).IsEqualTo("oakDoor");
        await Assert.That((string?)form["doorway"]!["head"]!["form"]).IsEqualTo("arched");
    }

    [Test]
    public async Task The_house_of_a_room_is_split_in_the_intent()
    {
        var intent = await Carried("map_intent_json", $$$$"""{"wools":[{"house":{"wings":[],"style":{{{{Brick}}}}}},{"house":null}],"spawns":[{"house":{"wings":[{"spec":{"roofSlab":null,"pitch":1}}]}}]}""");

        await Assert.That(Laid(intent["wools"]![0]!["house"]!["paint"], "wall")).IsEqualTo(45);
        await Assert.That(intent["wools"]![0]!["house"]!["style"]!["wall"]).IsNull();
        await Assert.That(intent["spawns"]![0]!["house"]!.ToJsonString()).IsEqualTo("""{"wings":[{"spec":{"pitch":1}}]}""");
    }

    [Test]
    [Arguments("""{"roomStyles":{"wool":null,"spawn":"brick"},"dressing":null}""")]
    [Arguments("""{"roomStyles":3,"dressing":{"styles":null,"props":[null,2,{"kind":null}]}}""")]
    [Arguments("""{"wools":[null,{"house":"hut"},{"house":{"style":null}}],"spawns":{}}""")]
    [Arguments("""[{"kind":"house"}]""")]
    [Arguments("\"house\"")]
    [Arguments("not json")]
    public async Task A_document_that_states_no_house_is_left_as_it_was(string stored) =>
        await Assert.That(await Said("sketch_layout_json", stored)).IsEqualTo(stored);

    [Test]
    [Arguments("{}")]
    [Arguments("""{"wall":null,"roof":null,"storeys":null,"windows":null,"doorway":null}""")]
    [Arguments("""{"wall":"brick","roof":4,"storeys":[null,"one"],"foundation":[],"porch":7,"paint":"red"}""")]
    [Arguments("""{"wall":{"stack":4,"extent":3},"foundation":{"surface":7},"storeys":[{"surface":2}]}""")]
    [Arguments("""{"wall":{"stack":{"bands":["brick",3]}}}""")]
    [Arguments("""{"wall":{"stack":{"bands":[null,{"thickness":2.5}]},"extent":2.5},"beams":{"block":null}}""")]
    public async Task A_style_with_parts_missing_or_unreadable_still_becomes_a_form(string style)
    {
        var layout = await Carried("sketch_layout_json", $$$"""{"roomStyles":{"wool":{{{style}}}}}""");

        await Assert.That(layout["roomStyles"]!["wool"]!["style"]!["storeys"]!.AsArray().Count).IsGreaterThan(0);
        await Assert.That(layout["roomStyles"]!["wool"]!["paint"]).IsTypeOf<JsonArray>();
    }

    [Test]
    public async Task A_house_of_the_library_becomes_a_form_and_a_paint_and_a_name_names_both()
    {
        var refinement = await Carried("refinement_json",
            """{"roomStyles":{"wool":{"library":"Hut"},"spawn":{"library":"hut","roof":{"pitch":2}}}}""",
            db => db.Execute("INSERT INTO room_style (id, name, created_at) VALUES (7, 'hut', NOW()); "
                + "INSERT INTO room_style_band (room_style_id, part, ordinal, block_id, thickness) VALUES (7, 'wall', 0, 45, 7)"),
            async db =>
            {
                await Assert.That(db.Execute<string>("SELECT name FROM house_style WHERE id = 7")).IsEqualTo("hut");
                await Assert.That(Laid(JsonNode.Parse(db.Execute<string>("SELECT rules FROM house_paint WHERE id = 7")), "wall")).IsEqualTo(45);
            });

        var (wool, spawn) = (refinement["roomStyles"]!["wool"]!, refinement["roomStyles"]!["spawn"]!);
        await Assert.That((string?)wool["style"]!["library"]).IsEqualTo("Hut");
        await Assert.That((string?)wool["paint"]!["library"]).IsEqualTo("Hut");
        await Assert.That(spawn["style"]!["roof"]!["pitch"]!.GetValue<int>()).IsEqualTo(2);
        await Assert.That(Laid(spawn["paint"], "wall")).IsEqualTo(45);
    }

    private static int? Laid(JsonNode? paint, string part) =>
        paint!.AsArray().First(rule => rule!["masks"]!.AsArray().Any(mask => mask!["parts"]?.AsArray().Any(named => (string?)named == part) ?? false))!["material"]!["id"]!.GetValue<int>();

    private static async Task<JsonNode> Carried(string kind, string stored, Action<DataConnection>? before = null, Func<DataConnection, Task>? after = null) =>
        JsonNode.Parse(await Said(kind, stored, before, after))!;

    private static async Task<string> Said(string kind, string stored, Action<DataConnection>? before = null, Func<DataConnection, Task>? after = null)
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 155);
        try
        {
            long artifact;
            await using (var db = TestDb.Connect())
            {
                before?.Invoke(db);
                artifact = StoredDocumentRows.Artifact(db, "board", kind, stored);
            }
            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 156);
            await using (var db = TestDb.Connect())
            {
                if (after is not null) await after(db);
                return StoredDocumentRows.Data(db, artifact);
            }
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
