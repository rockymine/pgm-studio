using System.Text.Json;
using System.Text.Json.Serialization;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Intent.Tests;

/// <summary>How an intent states its symmetry: a word of the closed list and a centre, and nothing else.</summary>
public sealed class MapSymmetryTests
{
    private static readonly JsonSerializerOptions Plain = new(JsonSerializerDefaults.Web);

    /// <summary>The options a route answers with, which hold a converter for every enum.</summary>
    private static readonly JsonSerializerOptions Route = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    [Test]
    public async Task The_words_a_document_states_are_the_words_the_modes_answer()
    {
        await Assert.That(Enum.GetValues<FoldMode>().Select(mode => mode.Word()).SequenceEqual(SymmetryModes.All)).IsTrue();
        foreach (var word in SymmetryModes.All)
            await Assert.That(FoldModes.OfWord(word)?.Word()).IsEqualTo(word);
    }

    [Test]
    public async Task A_stated_symmetry_is_stored_as_its_word_and_centre_and_reads_back()
    {
        foreach (var mode in Enum.GetValues<FoldMode>())
            foreach (var options in new[] { Plain, Route })
            {
                var stated = new MapIntent { Symmetry = new Fold(mode, 0.5, -3) };
                var symmetry = JsonSerializer.SerializeToNode(stated, options)!["symmetry"]!;
                await Assert.That(symmetry.ToJsonString()).IsEqualTo($$"""{"mode":"{{mode.Word()}}","centerX":0.5,"centerZ":-3}""");
                await Assert.That(symmetry.Deserialize<Fold>(options)).IsEqualTo(stated.Symmetry);
            }
    }

    [Test]
    [Arguments("\"mirror\"")]
    [Arguments("\"\"")]
    [Arguments("3")]
    public async Task A_mode_outside_the_list_is_refused_at_its_field(string mode)
    {
        foreach (var options in new[] { Plain, Route })
        {
            var refused = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<MapIntent>("{\"symmetry\":{\"mode\":" + mode + "}}", options));
            await Assert.That(refused.Path).IsEqualTo("$.symmetry.mode");
        }
    }
}
