using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using PgmStudio.Export;
using PgmStudio.Intent;
using PgmStudio.World;

namespace PgmStudio.Api.Tests;

/// <summary>GET /record narrowed by its words: which steps and blocks it answers, and what it refuses.</summary>
[NotInParallel("api-db")]
public sealed class RecordQuestionEndpointTests
{
    // A plate ten thick with a hill raised to thirty and a tunnel through it.
    private const string Board = """
        {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
          {"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":10}],
         "groups":[]} }],
         "modifiers": [
           { "id": "hill", "op": "level", "top": 30, "inner": 1, "outer": 1,
             "mask": { "areas": [ { "type": "polygon", "vertices": [[-10, -20], [10, -20], [10, 20], [-10, 20]] } ], "mirror": false } },
           { "id": "tunnel", "op": "tunnel", "seed": 3,
             "mask": { "areas": [ { "type": "polyline", "vertices": [[-20.5, 0.5], [20.5, 0.5]], "radius": 2.5 } ], "mirror": false } } ]}
        """;

    // A plate rolled with noise, so that two of the fixes run a second time and change blocks.
    private const string Rolled = """
        {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
          {"id":"a","type":"rectangle","operation":"add","min_x":-30,"min_z":-30,"max_x":30,"max_z":30,"height":10}],"groups":[]} }],
         "modifiers": [ {"id":"roll","op":"noise","seed":1,"sizes":[{"cell":8,"octaves":2,"rise":4}],"mask":{"areas":[{"type":"board"}]}} ]}
        """;

    // A plate with a basin of water in one half and a shape marked as kept clear in the other.
    private const string Pooled = """
        {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
          {"id":"a","type":"rectangle","operation":"add","min_x":-30,"min_z":-20,"max_x":30,"max_z":20,"height":10},
          {"id":"yard","type":"rectangle","operation":"add","min_x":10,"min_z":-5,"max_x":20,"max_z":5,"height":10,"keepClear":true}],"groups":[]} }],
         "modifiers": [ {"id":"pit","op":"crater","floor":3,"mask":{"areas":[{"type":"ellipse","center_x":-15,"center_z":0,"radius":7}],"mirror":false}} ],
         "dressing":{"props":[{"kind":"fluid","id":"mere","shape":"basin","level":6,"outline":{"type":"polygon","vertices":[[-26,-12],[-4,-12],[-4,12],[-26,12]]}}]}}
        """;

    private static async Task<string> FinishedAsync(HttpClient client, string board = Board)
    {
        var create = await client.PostAsJsonAsync("/api/sketch", new { name = $"RQ {Guid.NewGuid():N}", mode = "none" });
        var slug = (await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("slug").GetString()!;
        var put = await client.PutAsync($"/api/map/{slug}/sketch", new StringContent(board, Encoding.UTF8, "application/json"));
        await Assert.That(put.IsSuccessStatusCode).IsTrue();
        var finish = await client.PostAsync($"/api/map/{slug}/sketch/finish", null);
        await Assert.That(finish.IsSuccessStatusCode).IsTrue();
        return slug;
    }

    private static List<string> Rows(string text) =>
        [.. text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Skip(2).TakeWhile(line => !line.StartsWith("===")).Where(line => !line.StartsWith("     "))];

    [Test]
    public async Task The_first_line_names_the_pieces_a_name_of_the_map_stands_for()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client);
        var stored = await client.PutAsync($"/api/map/{slug}/intent", new StringContent("""
            {"meta":{"name":"Named"},"teams":[{"id":"red","name":"Red","color":"red","size":8}],
             "spawns":[{"id":"spawn-red","team":"red","point":{"x":25,"y":10,"z":25},
                        "protection":[{"points":[[20,20],[30,20],[30,30],[20,30]]}],"house":{"wings":[{"corners":[[22,22],[27,27]]}]}}]}
            """, Encoding.UTF8, "application/json"));
        await Assert.That(stored.IsSuccessStatusCode).IsTrue().Because(await stored.Content.ReadAsStringAsync());

        var named = await client.GetStringAsync($"/api/map/{slug}/record?piece=spawn-red");

        await Assert.That(named.Split('\n')[0]).Contains("piece=spawn-red (house:spawn:spawn-red#0, spawnPoint:spawn-red#0)");
        await Assert.That(Rows(named)).IsNotEmpty();
    }

    [Test]
    public async Task Each_word_narrows_the_steps_and_the_first_line_says_what_was_asked()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client);

        var all = await client.GetStringAsync($"/api/map/{slug}/record");
        var carve = await client.GetStringAsync($"/api/map/{slug}/record?piece=carve:tunnel&did=removed");
        var after = await client.GetStringAsync($"/api/map/{slug}/record?from=ground&to=caves");
        var hill = await client.GetStringAsync($"/api/map/{slug}/record?from=modifier:hill");
        var through = await client.GetStringAsync($"/api/map/{slug}/record?to=modifier:hill");

        await Assert.That(all.Split('\n')[0]).Contains("build record of");
        await Assert.That(carve.Split('\n')[0]).Contains("piece=carve:tunnel, did=removed");
        await Assert.That(Rows(carve).Count).IsEqualTo(1);
        await Assert.That(Rows(carve)[0]).Contains("carve:tunnel#0");
        await Assert.That(Rows(after).Any(row => row.Contains("carve:tunnel#0"))).IsTrue();
        await Assert.That(Rows(after).Any(row => row.Contains("shape:a"))).IsFalse();
        await Assert.That(Rows(through).Any(row => row.Contains("modifier:hill"))).IsTrue();
        await Assert.That(Rows(hill).Any(row => row.Contains("modifier:hill"))).IsFalse();
        await Assert.That(Rows(through).Count + Rows(hill).Count).IsEqualTo(Rows(all).Count);
    }

    [Test]
    public async Task The_counted_name_of_a_fix_asks_for_that_run_and_its_piece_name_for_every_run()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client, Rolled);

        var every = Rows(await client.GetStringAsync($"/api/map/{slug}/record?piece=fix:corners"));
        var second = Rows(await client.GetStringAsync($"/api/map/{slug}/record?piece={Uri.EscapeDataString("fix:corners #2")}"));

        await Assert.That(every.Count).IsGreaterThan(1);
        await Assert.That(second.Count).IsEqualTo(1);
        await Assert.That(second[0]).Contains("fix:corners #2");
        await Assert.That(every).Contains(second[0]);
    }

    [Test]
    public async Task A_narrowed_json_answer_gives_each_step_its_number_and_name()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client, Rolled);

        var cut = await client.GetFromJsonAsync<JsonElement>($"/api/map/{slug}/record?format=json&piece=fix:corners");
        var whole = await client.GetFromJsonAsync<JsonElement>($"/api/map/{slug}/record?format=json");
        var rows = Rows(await client.GetStringAsync($"/api/map/{slug}/record?piece=fix:corners"));
        var steps = cut.GetProperty("steps").EnumerateArray().ToList();

        await Assert.That(steps.Select(step => step.GetProperty("number").GetInt32()))
            .IsEquivalentTo(rows.Select(row => int.Parse(row.TrimStart().Split(' ')[0])));
        await Assert.That(steps.Select(step => step.GetProperty("name").GetString())).Contains("fix:corners #2");
        await Assert.That(whole.GetProperty("steps")[0].TryGetProperty("number", out _)).IsFalse();
    }

    [Test]
    public async Task Json_answers_the_steps_in_the_shape_of_the_record_file()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client);

        var json = await client.GetFromJsonAsync<JsonElement>($"/api/map/{slug}/record?format=json&piece=carve&did=removed");

        await Assert.That(json.GetProperty("steps").GetArrayLength()).IsEqualTo(1);
        await Assert.That(json.GetProperty("steps")[0].GetProperty("removed").GetArrayLength()).IsGreaterThan(0);
        await Assert.That(json.GetProperty("pieces")[0].GetProperty("unit").GetString()).IsEqualTo("tunnel");
    }

    [Test]
    [Arguments("piece=carve:nothing", "piece", "carve:tunnel")]
    [Arguments("did=eaten", "did", "removed")]
    [Arguments("did=,", "did", "removed")]
    [Arguments("piece=,", "piece", "carve:tunnel")]
    [Arguments("from=nowhere", "from", "modifier:hill")]
    [Arguments("to=9999", "to", "steps")]
    [Arguments("box=0,0,0,5,5", "box", "six whole numbers")]
    [Arguments("box=32,0,-46,32,60,-46", "box", "one past the last block")]
    [Arguments("from=caves&to=ground", "from", "comes after")]
    [Arguments("format=svg", "format", "text, json, png")]
    [Arguments("format=png&tone=mood", "tone", "piece")]
    [Arguments("format=png&corner=overhead", "corner", "south-west")]
    [Arguments("format=png&scale=big", "scale", "whole number")]
    [Arguments("format=png&upside=perhaps", "upside", "true or false")]
    [Arguments("did=stands,laid", "did", "alone")]
    [Arguments("masks=slope", "masks", "will not read")]
    [Arguments("masks=%7B%22kind%22%3A%22slope%22%7D", "masks", "not a JSON list")]
    [Arguments("masks=%5B%7B%22kind%22%3A%22steep%22%7D%5D", "masks", "steep")]
    public async Task A_word_that_cannot_be_read_is_refused_with_what_it_takes(string query, string field, string says)
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client);

        var answer = await client.GetAsync($"/api/map/{slug}/record?{query}");
        var body = await answer.Content.ReadAsStringAsync();

        await Assert.That(answer.StatusCode).IsEqualTo(HttpStatusCode.BadRequest).Because(body);
        await Assert.That(body).Contains($"\"{field}\"");
        await Assert.That(body).Contains(says);
    }

    private static string Masked(string slug, string masks, string words = "") =>
        $"/api/map/{slug}/record?masks={Uri.EscapeDataString(masks)}{words}";

    private static int Count(string text, string word) =>
        int.Parse(System.Text.RegularExpressions.Regex.Match(text.Split('\n')[0], $"([0-9]+) {word}").Groups[1].Value);

    [Test]
    public async Task A_mask_keeps_only_the_blocks_it_holds_for_and_the_row_names_them()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client);

        var all = await client.GetStringAsync($"/api/map/{slug}/record?piece=carve&did=removed");
        var high = await client.GetStringAsync(Masked(slug, """[{"kind":"height","from":12}]""", "&piece=carve&did=removed"));
        var rest = await client.GetStringAsync(Masked(slug, """[{"kind":"height","to":11}]""", "&piece=carve&did=removed"));

        await Assert.That(Count(high, "removed")).IsGreaterThan(0);
        await Assert.That(Count(rest, "removed")).IsGreaterThan(0);
        await Assert.That(Count(high, "removed") + Count(rest, "removed")).IsEqualTo(Count(all, "removed"));
        await Assert.That(high).Contains("Stone ");
    }

    [Test]
    [Arguments("mere")]
    [Arguments("fluid")]
    [Arguments("kept clear")]
    public async Task A_mask_across_finds_a_thing_and_a_place_at_the_moment_asked(string of)
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client, Pooled);
        var mask = $$"""[{"kind":"blocks","of":"{{of}}","side":"across","within":2}]""";

        var near = await client.GetStringAsync(Masked(slug, mask, "&piece=shape:a&did=stands"));
        var all = await client.GetStringAsync($"/api/map/{slug}/record?piece=shape:a&did=stands");

        await Assert.That(Count(near, "standing")).IsGreaterThan(0);
        await Assert.That(Count(near, "standing")).IsLessThan(Count(all, "standing"));
    }

    [Test]
    public async Task A_depth_mask_looks_at_the_ground_right_before_a_removal()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client);

        var buried = await client.GetStringAsync(Masked(slug, """[{"kind":"depth","from":2}]""", "&piece=carve&did=removed"));
        var top = await client.GetStringAsync(Masked(slug, """[{"kind":"depth","to":1}]""", "&piece=carve&did=removed"));
        var all = await client.GetStringAsync($"/api/map/{slug}/record?piece=carve&did=removed");

        await Assert.That(Count(buried, "removed") + Count(top, "removed")).IsEqualTo(Count(all, "removed"));
        await Assert.That(Count(buried, "removed")).IsGreaterThan(Count(top, "removed"));
    }

    [Test]
    public async Task Stands_counts_what_is_there_at_the_end_and_to_moves_that_moment()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client);

        var laid = await client.GetStringAsync($"/api/map/{slug}/record?piece=modifier:hill&did=laid");
        var before = await client.GetStringAsync($"/api/map/{slug}/record?piece=modifier:hill&did=stands&to=modifier:hill");
        var end = await client.GetStringAsync($"/api/map/{slug}/record?piece=modifier:hill&did=stands");

        await Assert.That(Count(before, "standing")).IsEqualTo(Count(laid, "laid"));
        await Assert.That(Count(end, "standing")).IsLessThan(Count(before, "standing"));
        await Assert.That(Count(end, "standing")).IsGreaterThan(0);
    }

    [Test]
    public async Task Stands_names_the_block_that_stands_where_a_paint_covered_the_laid_one()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var painted = Board.TrimEnd().TrimEnd('}') + """
            , "paint": [{ "id": "crown", "material": { "kind": "solid", "id": 172, "data": 0 }, "masks": [{ "kind": "height", "from": 20 }] }] }
            """;
        var slug = await FinishedAsync(client, painted);
        var world = BuiltWorlds.Of(painted, new MapIntent(), pastRefusals: true).World;

        var text = await client.GetStringAsync($"/api/map/{slug}/record?did=stands&piece=modifier:hill");
        var json = await client.GetFromJsonAsync<JsonElement>($"/api/map/{slug}/record?did=stands&piece=modifier:hill&format=json");

        var named = json.GetProperty("steps").EnumerateArray().SelectMany(step => step.GetProperty("laid").EnumerateArray()).ToList();
        await Assert.That(text).Contains("Hardened Clay ");
        await Assert.That(named.Any(part => part.GetProperty("block")[0].GetInt32() == 172)).IsTrue();
        var folder = Directory.CreateTempSubdirectory("record-stands-");
        File.WriteAllText(Path.Combine(folder.FullName, "provenance.json"), json.GetRawText());
        var read = WorldProvenanceFile.TryRead(folder.FullName)!;
        folder.Delete(recursive: true);
        var wrong = read.Steps.SelectMany(step => step.Laid).SelectMany(part => part.Columns.SelectMany(column => column.Value.Courses()
            .Where(y => world.GetBlock(column.Key.X, y, column.Key.Z) != part.Block)));
        await Assert.That(wrong.Count()).IsEqualTo(0);
    }

    [Test]
    public async Task A_picture_of_what_stands_is_drawn()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client);

        var answer = await client.GetAsync($"/api/map/{slug}/record?format=png&piece=modifier:hill&did=stands");

        await Assert.That(answer.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That((await answer.Content.ReadAsByteArrayAsync()).Take(4)).IsEquivalentTo(new byte[] { 137, 80, 78, 71 });
    }

    [Test]
    [Arguments("piece=house")]
    [Arguments("box=500,0,500,510,10,510")]
    public async Task A_question_no_step_answers_is_an_empty_table_that_says_so(string query)
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client);

        var text = await client.GetStringAsync($"/api/map/{slug}/record?{query}");

        await Assert.That(text).Contains("0 steps");
        await Assert.That(text).Contains("No step of the record answers it.");
    }

    [Test]
    public async Task A_new_sketch_with_nothing_drawn_answers_an_empty_table_and_an_unknown_map_is_not_found()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var create = await client.PostAsJsonAsync("/api/sketch", new { name = $"RQ {Guid.NewGuid():N}", mode = "none" });
        var slug = (await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("slug").GetString()!;

        var empty = await client.GetStringAsync($"/api/map/{slug}/record?piece=carve");
        var unknown = await client.GetAsync("/api/map/no-such-map/record?piece=carve");

        await Assert.That(empty).Contains("No step of the record answers it.");
        await Assert.That(unknown.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Png_draws_the_blocks_of_the_answer_and_each_picture_word_changes_it()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client);
        Task<HttpResponseMessage> Ask(string words) => client.GetAsync($"/api/map/{slug}/record?format=png&{words}");

        var plain = await Ask("piece=carve");
        var picture = await plain.Content.ReadAsByteArrayAsync();

        await Assert.That(plain.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(plain.Content.Headers.ContentType!.MediaType).IsEqualTo("image/png");
        await Assert.That(picture.Take(4)).IsEquivalentTo(new byte[] { 137, 80, 78, 71 });
        foreach (var word in new[] { "tone=kind", "corner=north-west", "scale=5", "upside=true" })
            await Assert.That((await (await Ask($"piece=carve&{word}")).Content.ReadAsByteArrayAsync()).SequenceEqual(picture))
                .IsFalse().Because(word);
    }

    [Test]
    public async Task A_picture_of_no_block_is_refused_as_nothing_to_draw()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var slug = await FinishedAsync(client);

        var answer = await client.GetAsync($"/api/map/{slug}/record?format=png&piece=house");

        await Assert.That(answer.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(await answer.Content.ReadAsStringAsync()).Contains("no block to draw");
    }
}
