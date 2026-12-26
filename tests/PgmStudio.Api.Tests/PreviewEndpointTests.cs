using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using PgmStudio.Render.Image;

namespace PgmStudio.Api.Tests;

/// <summary><c>POST /api/preview</c>: a sketch posted instead of stored, answered as a map's build answers it.</summary>
[NotInParallel("api-db")]
public sealed class PreviewEndpointTests
{
    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

    private static Task<HttpResponseMessage> PreviewAsync(HttpClient client, string body, string query = "?format=text") =>
        client.PostAsync($"/api/preview{query}", Json(body));

    private static string Recipe(IEnumerable<(int X, int Y, int Z)> blocks, int x = 0, int z = 0)
    {
        var rows = string.Join(',', blocks.Select(at => $"[{at.X},{at.Y},{at.Z},35,14]"));
        return $$$"""
            "dressing":{"styles":{"s":{"kind":"recipe","label":"object","parts":[{"name":"body","blocks":[{{{rows}}}]}]}},
              "props":[{"kind":"recipe","id":"thing","x":{{{x}}},"z":{{{z}}},"style":"s","seed":1}]}
            """;
    }

    private static string Stack(int courses, int from = 0) =>
        "{" + Recipe(Enumerable.Range(from, courses).Select(y => (0, y, 0))) + "}";

    private static async Task<string> TextAsync(HttpClient client, string body)
    {
        var answer = await PreviewAsync(client, body);
        var text = await answer.Content.ReadAsStringAsync();
        await Assert.That(answer.StatusCode).IsEqualTo(HttpStatusCode.OK).Because(text);
        return text;
    }

    [Test]
    public async Task A_line_longer_than_a_sample_patch_stands_whole()
    {
        using var client = ApiTestFactory.Shared.CreateClient();

        var text = await TextAsync(client, "{" + Recipe(Enumerable.Range(-20, 41).Select(x => (x, 0, 0))) + "}");

        await Assert.That(text).Contains("stands 41 wide, 1 high, 1 deep");
        await Assert.That(text).Contains(" 41\n");
    }

    [Test]
    public async Task A_loose_block_and_a_thing_over_the_ground_are_named()
    {
        using var client = ApiTestFactory.Shared.CreateClient();

        var loose = await TextAsync(client, "{" + Recipe([(0, 0, 0), (5, 3, 0)]) + "}");
        var floating = await TextAsync(client, Stack(3, from: 1));
        var sound = await TextAsync(client, Stack(3));

        await Assert.That(loose).Contains("piece held");
        await Assert.That(floating).Contains("piece held");
        await Assert.That(sound).DoesNotContain("piece held");
    }

    [Test]
    [Arguments("""{"styles":{"s":{"kind":"boulder"}},"dressing":{"props":[{"kind":"boulder","id":"a","x":0,"z":0,"style":"s"}]}}""")]
    [Arguments("""{"dressing":{"styles":{"s":{"kind":"boulder"}},"props":[{"kind":"boulder","id":"a","x":0,"z":0,"style":"t"}]}}""")]
    [Arguments("""{"dressing":{"props":[{"kind":"recipe","id":"a","x":0,"z":0,"style":{"kind":"recipe","label":"object","parts":[{"name":"body","blocks":[[0,0,0,1,0]]}]}}]}}""")]
    public async Task A_recipe_that_is_not_in_the_documents_styles_is_refused_by_name(string body)
    {
        using var client = ApiTestFactory.Shared.CreateClient();

        var answer = await PreviewAsync(client, body);
        var text = await answer.Content.ReadAsStringAsync();

        await Assert.That(answer.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity).Because(text);
        await Assert.That(text).Contains("DR-DOC");
    }

    [Test]
    public async Task A_house_the_build_refuses_answers_its_finding()
    {
        using var client = ApiTestFactory.Shared.CreateClient();

        var answer = await PreviewAsync(client, """
            {"dressing":{"props":[{"kind":"house","id":"h","seed":1,"style":{},
              "wings":[{"corners":[[0,0],[7,7]]},{"corners":[[0,8],[1,12]]}]}]}}
            """);

        await Assert.That(answer.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
        await Assert.That(await answer.Content.ReadAsStringAsync()).Contains("HP4");
    }

    [Test]
    public async Task A_house_with_a_joint_that_is_no_junction_stands_with_the_complaint()
    {
        using var client = ApiTestFactory.Shared.CreateClient();

        var answer = await PreviewAsync(client, """
            {"dressing":{"props":[{"kind":"house","id":"h","seed":1,"style":{},
              "wings":[{"corners":[[0,0],[7,7]]},{"corners":[[0,7],[4,11]]}]}]}}
            """);

        await Assert.That(answer.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(answer.Headers.Contains("Pgm-Warnings")).IsTrue();
        await Assert.That(await answer.Content.ReadAsStringAsync()).Contains("wings share no block");
    }

    [Test]
    public async Task A_house_is_not_asked_whether_a_spawn_reaches_it()
    {
        using var client = ApiTestFactory.Shared.CreateClient();

        var text = await TextAsync(client, """
            {"dressing":{"props":[{"kind":"house","id":"h","seed":1,"style":{},"wings":[{"corners":[[0,0],[7,7]]}]}]}}
            """);

        await Assert.That(text).DoesNotContain("house entered");
    }

    [Test]
    public async Task The_same_body_stored_on_a_map_holds_the_same_blocks()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var body = $$$"""
            {"layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
                {"id":"a","type":"rectangle","operation":"add","min_x":-10,"max_x":10,"min_z":-10,"max_z":10,"height":4}]}}],
             {{{Recipe([(0, 0, 0), (0, 1, 0), (0, 2, 0)])}}}}
            """;
        var text = await TextAsync(client, body);

        var create = await client.PostAsJsonAsync("/api/sketch", new { name = $"Preview {Guid.NewGuid():N}", mode = "none" });
        var slug = (await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("slug").GetString()!;
        var put = await client.PutAsync($"/api/map/{slug}/sketch", Json(body));
        await Assert.That(put.IsSuccessStatusCode).IsTrue();
        var finish = await client.PostAsync($"/api/map/{slug}/sketch/finish", null);
        await Assert.That(finish.IsSuccessStatusCode).IsTrue().Because(await finish.Content.ReadAsStringAsync());
        var column = await client.GetStringAsync($"/api/map/{slug}/column?at=0,0");

        await Assert.That(text).Contains("y 4   y 6   3");
        await Assert.That(column.Split('\n').Count(line => line.Contains("Red Wool"))).IsEqualTo(3);
    }

    [Test]
    public async Task Without_textures_the_answer_is_four_isometric_corners()
    {
        using var client = ApiTestFactory.Shared.CreateClient();

        var picture = await PreviewAsync(client, Stack(3), "");
        var single = await PreviewAsync(client, Stack(3), "?yaw=45");

        await Assert.That(picture.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(picture.Content.Headers.ContentType!.MediaType).IsEqualTo("image/png");
        await Assert.That(single.StatusCode).IsEqualTo(HttpStatusCode.ServiceUnavailable);
    }

    [Test]
    public async Task With_textures_it_answers_six_pictures_or_the_one_asked_for()
    {
        using var client = TexturedFactory.Shared.CreateClient();

        var six = await PreviewAsync(client, Stack(3), "");
        var one = await PreviewAsync(client, Stack(3), "?yaw=45&pitch=20");

        await Assert.That(six.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(one.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var mosaic = PngReader.Decode(await six.Content.ReadAsByteArrayAsync());
        await Assert.That(mosaic.Width).IsGreaterThan(1100);
        await Assert.That(mosaic.Height).IsGreaterThan(760);
    }
}
