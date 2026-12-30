using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using PgmStudio.Api.Endpoints;

namespace PgmStudio.Api.Tests;

/// <summary>
/// Every route that takes a JSON body refuses a body that differs from the form its API document states, and names the
/// place. The routes and fields are read from the document, so a new route or field is tried without a line here.
///
/// <para>Runs against the <c>pgm_studio_test</c> schema, so it runs serially with the other DB suites.</para>
/// </summary>
[NotInParallel("api-db")]
public sealed class StatedFormTests
{
    private const string MadeUpWord = "not-a-word-of-any-list";
    private const string MadeUpName = "notAFieldOfAnyForm";

    private sealed record Probe(string Verb, string Route, string Url, string Path, string Body, string Why);

    [Test]
    public async Task A_null_a_wrong_kind_a_made_up_word_and_an_unknown_field_are_refused_at_their_place_on_every_route()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        var text = await client.GetStringAsync("/api/openapi/v1.json");
        var forms = BodyForm.Of(text);
        var probes = Probes(JsonNode.Parse(text)!.AsObject());

        var missed = new List<string>();
        foreach (var probe in probes)
        {
            using var body = JsonDocument.Parse(probe.Body);
            var found = forms.Faults(BodyForm.Key(probe.Verb, probe.Route), body.RootElement, probe.Verb == "PATCH");
            if (!found.Any(finding => (finding.Field ?? "") == probe.Path))
                missed.Add($"{probe.Verb} {probe.Route} {probe.Why} at `{probe.Path}`: {probe.Body}");
        }

        await Assert.That(probes.Count).IsGreaterThan(500);
        await Assert.That(missed).IsEmpty().Because($"{missed.Count} of {probes.Count} went through:\n{string.Join('\n', missed.Take(30))}");
    }

    [Test]
    public async Task Every_route_that_takes_a_body_answers_a_faulty_one_400_with_its_place()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        var probes = Probes(JsonNode.Parse(await client.GetStringAsync("/api/openapi/v1.json"))!.AsObject());

        var missed = new List<string>();
        foreach (var probe in probes.DistinctBy(probe => (probe.Verb, probe.Route)))
        {
            var (status, answer) = await SendAsync(client, probe, Encoding.UTF8.GetBytes(probe.Body));
            if (status != HttpStatusCode.BadRequest || !NamesThePlace(answer, probe.Path))
                missed.Add($"{probe.Verb} {probe.Url} {probe.Why} at `{probe.Path}`: {(int)status} {answer[..Math.Min(answer.Length, 200)]}");
        }

        await Assert.That(missed).IsEmpty();
    }

    /// <summary>A replacement takes back the names the read of its route answers.</summary>
    [Test]
    public async Task What_a_replacement_reads_back_is_not_an_unknown_field()
    {
        var found = await FaultsAsync("PUT", "/api/themes/{id}", """{"id":1,"seeded":false,"name":"t","paint":[]}""");

        await Assert.That(found).IsEmpty();
    }

    /// <summary>A name in another case, an older spelling and a second shape of one field are each refused.</summary>
    [Test]
    [Arguments("""{"Layers":[]}""", "Layers")]
    [Arguments("""{"Themes":{}}""", "Themes")]
    [Arguments("""{"layers":[{"layout":{"shapes":[{"Height":3}]}}]}""", "layers[0].layout.shapes[0].Height")]
    [Arguments("""{"dressing":{"pieces":[{"kind":"tree","Style":"oak"}]}}""", "dressing.pieces[0].Style")]
    [Arguments("""{"dressing":{"pieces":[{"kind":"tree","recipe":"oak","species":"birch"}]}}""", "dressing.pieces[0].species")]
    [Arguments("""{"dressing":{"pieces":[{"kind":"tree","recipe":"oak","styles":{}}]}}""", "dressing.pieces[0].styles")]
    [Arguments("""{"dressing":{"pieces":[{"kind":"boulder","recipe":"r","size":9}]}}""", "dressing.pieces[0].size")]
    [Arguments("""{"dressing":{"pieces":[{"kind":"boulder","blockId":1}]}}""", "dressing.pieces[0].blockId")]
    [Arguments("""{"dressing":{"pieces":[{"kind":"house","recipe":"h","points":[[0,0],[6,6]]}]}}""", "dressing.pieces[0].points")]
    [Arguments("""{"dressing":{"pieces":[{"kind":"house","recipe":{}}]}}""", "dressing.pieces[0].recipe")]
    [Arguments("""{"dressing":{"pieces":[{"kind":"house","recipe":"h","wings":[[[0,0],[6,6]]]}]}}""", "dressing.pieces[0].wings[0]")]
    [Arguments("""{"themes":{"t":{"paint":[{"id":"a","material":{"kind":"voronoi","rimWidth":2}}]}}}""", "themes.t.paint[0].material.rimWidth")]
    [Arguments("""{"dressing":{"props":[]}}""", "dressing.props")]
    [Arguments("""{"dressing":{"styles":{}}}""", "dressing.styles")]
    [Arguments("""{"dressing":{"pieces":[{"kind":"tree","style":"oak"}]}}""", "dressing.pieces[0].style")]
    [Arguments("""{"dressing":{"pieces":[{"kind":"recipe","recipe":"oak"}]}}""", "dressing.pieces[0].kind")]
    [Arguments("""{"dressing":{"recipes":{"boat":{"kind":"blocks","label":"object","parts":[]}}}}""", "dressing.recipes.boat.label")]
    [Arguments("""{"things":[]}""", "things")]
    [Arguments("""{"layers":[{"thing":"barn"}]}""", "layers[0].thing")]
    public async Task A_name_or_a_shape_the_form_does_not_state_is_refused(string body, string field)
    {
        var found = await FaultsAsync("PUT", "/api/map/{slug}/sketch", body);

        await Assert.That(found).Contains(field);
    }

    private static async Task<List<string?>> FaultsAsync(string verb, string route, string body)
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        var forms = BodyForm.Of(await client.GetStringAsync("/api/openapi/v1.json"));

        using var stated = JsonDocument.Parse(body);
        return [.. forms.Faults(BodyForm.Key(verb, route), stated.RootElement, patch: false).Select(finding => finding.Field)];
    }

    [Test]
    public async Task A_body_with_a_byte_order_mark_is_read_like_any_other()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        var probe = new Probe("PUT", "/api/map/{slug}/intent", "/api/map/1/intent", "spawns[0]", "", "an empty entry");

        var (status, answer) = await SendAsync(client, probe, [0xEF, 0xBB, 0xBF, .. """{"spawns":[null]}"""u8]);

        await Assert.That(status).IsEqualTo(HttpStatusCode.BadRequest).Because(answer);
        await Assert.That(NamesThePlace(answer, probe.Path)).IsTrue().Because(answer);
    }

    [Test]
    public async Task A_theme_with_an_empty_rule_is_refused_at_the_door()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        var probe = new Probe("PUT", "/api/themes/{id}", "/api/themes/1", "paint[0]", """{"name":"t","paint":[null]}""", "an empty rule");

        var (status, answer) = await SendAsync(client, probe, Encoding.UTF8.GetBytes(probe.Body));

        await Assert.That(status).IsEqualTo(HttpStatusCode.BadRequest).Because(answer);
        await Assert.That(NamesThePlace(answer, probe.Path)).IsTrue().Because(answer);
    }

    private static async Task<(HttpStatusCode, string)> SendAsync(HttpClient client, Probe probe, byte[] body)
    {
        using var request = new HttpRequestMessage(new HttpMethod(probe.Verb), probe.Url) { Content = new ByteArrayContent(body) };
        request.Content.Headers.ContentType = new("application/json");
        using var response = await client.SendAsync(request);
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    private static bool NamesThePlace(string answer, string path)
    {
        var findings = JsonNode.Parse(answer)?["findings"]?.AsArray();
        return findings is not null && findings.Any(finding => (finding!["field"]?.GetValue<string>() ?? "") == path);
    }

    // ----- the fields of the document -----

    private static List<Probe> Probes(JsonObject document)
    {
        var schemas = document["components"]!["schemas"]!.AsObject();
        var probes = new List<Probe>();
        foreach (var (route, verbs) in document["paths"]!.AsObject())
            foreach (var (verb, operation) in verbs!.AsObject())
            {
                if (operation?["requestBody"]?["content"]?["application/json"]?["schema"] is not JsonObject body) continue;
                var url = Regex.Replace(route, @"\{[^}]+\}", "1");
                new Walker(schemas, verb.ToUpperInvariant(), route, url, probes).Value(body, "", node => node, [], entry: false, field: false);
            }
        return probes;
    }

    private sealed class Walker(JsonObject schemas, string verb, string route, string url, List<Probe> probes)
    {
        private bool Patch => verb == "PATCH";

        /// <summary>Probes the value at <paramref name="path"/>, which <paramref name="wrap"/> puts into a whole body,
        /// and everything under it.</summary>
        public void Value(JsonObject schema, string path, Func<JsonNode?, JsonNode?> wrap, HashSet<string> seen, bool entry, bool field, bool branch = false)
        {
            var nullable = false;
            var names = new List<string>();
            while (true)
            {
                nullable |= schema["nullable"]?.GetValue<bool>() == true || schema["x-nullable"]?.GetValue<bool>() == true;
                if (schema["$ref"] is { } reference)
                {
                    var name = reference.GetValue<string>().Split('/')[^1];
                    if (seen.Contains(name)) return;
                    names.Add(name);
                    schema = schemas[name]!.AsObject();
                    continue;
                }
                var single = (schema["oneOf"] ?? (schema.ContainsKey("properties") ? null : schema["allOf"])) as JsonArray;
                if (single is { Count: 1 } && schema["type"] is null) { schema = single[0]!.AsObject(); continue; }
                break;
            }
            // A statement may name a piece of the library under it, which its own reader checks.
            var within = new HashSet<string>(seen.Concat(names));

            var type = schema["type"]?.GetValue<string>();
            var properties = Properties(schema);
            var discriminated = schema["discriminator"] is not null;
            if (type is null && (properties.Count > 0 || discriminated)) type = "object";

            var refusesNull = !branch && (entry ? !nullable : field && !nullable && !Patch && type is not null);
            if (refusesNull) Add(path, wrap(null), "a null");

            if ((schema["anyOf"] ?? schema["oneOf"]) is JsonArray branches)
            {
                Union(branches, path, wrap, within);
                return;
            }
            if (!branch && WrongKind(type) is { } wrong && path.Length > 0) Add(path, wrap(wrong), "a value of the wrong kind");
            if (!branch && (schema["enum"] is JsonArray || schema["pattern"] is not null) && type is "string")
                Add(path, wrap(MadeUpWord), "a made-up word");

            if (type == "array" && schema["items"] is JsonObject items)
                Value(items, $"{path}[0]", node => wrap(new JsonArray(node)), within, entry: true, field: false);
            if (type != "object") return;

            if (discriminated)
            {
                var kind = schema["discriminator"]!["propertyName"]!.GetValue<string>();
                foreach (var (word, target) in schema["discriminator"]!["mapping"]!.AsObject())
                {
                    var leaf = schemas[target!.GetValue<string>().Split('/')[^1]]!.AsObject();
                    var own = Properties(leaf);
                    own.Remove(kind);
                    Object(own, path, node => { node[kind] = word; return wrap(node); }, within);
                    if (!branch) Add(Under(path, MadeUpName), wrap(new JsonObject { [kind] = word, [MadeUpName] = 1 }), "an unknown field");
                }
                Add(Under(path, kind), wrap(new JsonObject { [kind] = null }), "a null");
                Add(Under(path, kind), wrap(new JsonObject { [kind] = 7 }), "a value of the wrong kind");
                Add(Under(path, kind), wrap(new JsonObject { [kind] = MadeUpWord }), "a made-up kind");
                return;
            }
            Object(properties, path, wrap, within);
            if (properties.Count > 0 && schema["additionalProperties"] is not JsonObject)
                Add(Under(path, MadeUpName), wrap(new JsonObject { [MadeUpName] = 1 }), "an unknown field");
            if (schema["additionalProperties"] is JsonObject values)
                Value(values, Under(path, "k"), node => wrap(new JsonObject { ["k"] = node }), within, entry: true, field: false);
        }

        /// <summary>Probes inside each object and list a field may be; a name form is left out, which a value without a
        /// name does not take.</summary>
        private void Union(JsonArray branches, string path, Func<JsonNode?, JsonNode?> wrap, HashSet<string> seen)
        {
            foreach (var one in branches.OfType<JsonObject>())
            {
                if (one["$ref"]?.GetValue<string>().EndsWith("/StatedName", StringComparison.Ordinal) == true) continue;
                Value(one, path, wrap, seen, entry: false, field: false, branch: true);
            }
        }

        private void Object(Dictionary<string, JsonObject> properties, string path, Func<JsonObject, JsonNode?> wrap, HashSet<string> seen)
        {
            foreach (var (name, schema) in properties)
                if (name is not ("use" or "library"))
                    Value(schema, Under(path, name), node => wrap(new JsonObject { [name] = node }), seen, entry: false, field: true);
        }

        private Dictionary<string, JsonObject> Properties(JsonObject schema)
        {
            var found = new Dictionary<string, JsonObject>();
            foreach (var part in (schema["allOf"] as JsonArray)?.OfType<JsonObject>() ?? [])
            {
                var held = part["$ref"] is { } parent ? schemas[parent.GetValue<string>().Split('/')[^1]]!.AsObject() : part;
                foreach (var (name, field) in Properties(held)) found[name] = field;
            }
            foreach (var (name, field) in schema["properties"] as JsonObject ?? []) found[name] = field!.AsObject();
            return found;
        }

        private static string Under(string path, string name) => path.Length == 0 ? name : $"{path}.{name}";

        private static JsonNode? WrongKind(string? type) => type switch
        {
            "object" or "array" or "integer" or "number" or "boolean" => JsonValue.Create(MadeUpWord),
            "string" => JsonValue.Create(7),
            _ => null,
        };

        private void Add(string path, JsonNode? body, string why) =>
            probes.Add(new(verb, route, url, path, body?.ToJsonString() ?? "null", why));
    }
}
