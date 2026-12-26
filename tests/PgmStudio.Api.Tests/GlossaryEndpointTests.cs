using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace PgmStudio.Api.Tests;

/// <summary><c>GET /api/glossary</c> — the words a rule uses, served for a reader to look up before a run.</summary>
[NotInParallel("api-db")]
public sealed class GlossaryEndpointTests
{
    private sealed record Named(string Name, string Mark);

    private sealed record Row(string Term, string Definition, List<Named> AlsoCalled, List<string> Related, string Group);

    private static async Task<List<Row>> GlossaryAsync(string query = "")
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var resp = await client.GetAsync($"/api/glossary{query}");
        await Assert.That(resp.StatusCode).IsEqualTo(HttpStatusCode.OK);
        return (await resp.Content.ReadFromJsonAsync<List<Row>>(new JsonSerializerOptions(JsonSerializerDefaults.Web)))!;
    }

    [Test]
    public async Task Every_term_is_served()
    {
        var served = await GlossaryAsync();

        await Assert.That(served.Select(row => row.Term)).IsEquivalentTo(PgmStudio.Vocabulary.Glossary.Terms.Select(term => term.Term));
    }

    /// <summary>A reader meets the older name in a field or a document and asks for that; the answer is the
    /// term it now goes by.</summary>
    [Test]
    public async Task Another_name_answers_its_term()
    {
        var row = (await GlossaryAsync("?term=build%20region")).Single();

        await Assert.That(row.Term).IsEqualTo("build zone");
        await Assert.That(row.AlsoCalled.Select(other => other.Name)).Contains("build region");
    }

    /// <summary>A name marked as a field is one the API's schema holds, so a removed field leaves its mark
    /// behind.</summary>
    [Test]
    public async Task Every_name_marked_field_is_in_the_schema()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        using var schema = await JsonDocument.ParseAsync(await client.GetStreamAsync("/api/openapi/v1.json"));
        var held = new HashSet<string>(StringComparer.Ordinal);
        Gather(schema.RootElement, held);
        foreach (var segment in schema.RootElement.GetProperty("paths").EnumerateObject().SelectMany(path => path.Name.Split('/')))
            held.Add(PgmStudio.Vocabulary.Glossary.Key(segment));

        var named = (await GlossaryAsync()).SelectMany(row => row.AlsoCalled)
            .Where(other => other.Mark == PgmStudio.Vocabulary.NameMarks.Field).Select(other => other.Name).ToList();

        await Assert.That(named).IsNotEmpty();
        await Assert.That(named.Where(name => !held.Contains(PgmStudio.Vocabulary.Glossary.Key(name))
            && !held.Contains(PgmStudio.Vocabulary.Glossary.Key(name) + "s"))).IsEmpty();
    }

    private static void Gather(JsonElement element, HashSet<string> held)
    {
        if (element.ValueKind == JsonValueKind.Array)
            foreach (var item in element.EnumerateArray()) Gather(item, held);
        if (element.ValueKind != JsonValueKind.Object) return;
        foreach (var member in element.EnumerateObject())
        {
            if (member.NameEquals("properties") && member.Value.ValueKind == JsonValueKind.Object)
                foreach (var property in member.Value.EnumerateObject()) held.Add(PgmStudio.Vocabulary.Glossary.Key(property.Name));
            if (member.NameEquals("enum") && member.Value.ValueKind == JsonValueKind.Array)
                foreach (var value in member.Value.EnumerateArray().Where(value => value.ValueKind == JsonValueKind.String))
                    held.Add(PgmStudio.Vocabulary.Glossary.Key(value.GetString()!));
            Gather(member.Value, held);
        }
    }

    [Test]
    public async Task A_field_name_answers_its_term_in_the_spelling_the_schema_uses()
    {
        await Assert.That((await GlossaryAsync("?term=maxPlayers")).Single().Term).IsEqualTo("team size");
        await Assert.That((await GlossaryAsync("?term=roomStyles")).Single().Term).IsEqualTo("house");
    }

    [Test]
    public async Task A_word_that_is_not_defined_is_an_empty_list()
    {
        await Assert.That(await GlossaryAsync("?term=zzz")).IsEmpty();
    }
}
