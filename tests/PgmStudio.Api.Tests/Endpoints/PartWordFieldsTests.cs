using System.Reflection;
using System.Text.Json;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Tests;

/// <summary>The API document names every part word on the fields that take one.</summary>
public sealed class PartWordFieldsTests
{
    [Test]
    [Arguments("MaskJson")]
    [Arguments("PlacementRuleJson")]
    public async Task The_description_of_parts_names_every_word(string schema)
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        using var document = JsonDocument.Parse(await client.GetStringAsync("/api/openapi/v1.json"));
        var description = document.RootElement.GetProperty("components").GetProperty("schemas").GetProperty(schema)
            .GetProperty("properties").GetProperty("parts").GetProperty("description").GetString()!;

        var words = typeof(StampParts).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral).Select(field => (string)field.GetRawConstantValue()!)
            .Where(word => !word.Contains('/'));
        foreach (var word in words)
            await Assert.That(description).Contains($"`{word}`");
    }
}
