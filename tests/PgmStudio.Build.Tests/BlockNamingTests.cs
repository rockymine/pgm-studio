using PgmStudio.Build.Painting;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

/// <summary>A document states a block by its numbers, by its name, or by both, and the two have to be one block.</summary>
public sealed class BlockNamingTests
{
    private static SolidMaterial Solid(string fields) =>
        (SolidMaterial)TerrainThemeJson.DeserializeMaterial($$"""{ "kind": "solid", {{fields}} }""");

    [Test]
    [Arguments("\"name\": \"Andesite\"")]
    [Arguments("\"name\": \"andesite\"")]
    [Arguments("\"id\": 1, \"data\": 5")]
    [Arguments("\"id\": 1, \"data\": 5, \"name\": \"Andesite\"")]
    [Arguments("\"id\": 1, \"name\": \"Andesite\"")]
    public async Task The_name_the_numbers_and_both_read_as_one_block(string fields) =>
        await Assert.That(Solid(fields)).IsEqualTo(new SolidMaterial(Blocks.Stone, 5));

    [Test]
    [Arguments("\"id\": 1, \"data\": 3, \"name\": \"Andesite\"")]
    [Arguments("\"id\": 1, \"data\": 5, \"name\": \"Stone\"")]
    [Arguments("\"id\": 2, \"name\": \"Andesite\"")]
    [Arguments("\"name\": \"Moon Rock\"")]
    public async Task A_name_of_another_block_or_of_none_is_refused_at_the_name(string fields)
    {
        var fault = await Assert.That(() => Solid(fields)).Throws<DocumentFault>();
        await Assert.That(fault!.Message).Contains("name");
    }

    [Test]
    public async Task The_axis_a_log_lies_on_does_not_make_it_another_block() =>
        await Assert.That(Solid("\"id\": 17, \"data\": 9, \"name\": \"Spruce Log\"")).IsEqualTo(new SolidMaterial(Blocks.Log, 9));

    [Test]
    public async Task A_family_name_stands_beside_any_kind_of_it() =>
        await Assert.That(Solid("\"id\": 35, \"data\": 14, \"name\": \"Wool\"")).IsEqualTo(new SolidMaterial(Blocks.Wool, 14));

    [Test]
    public async Task A_name_is_read_inside_a_pattern()
    {
        var checker = TerrainThemeJson.DeserializeMaterial(
            """{ "kind": "checker", "size": 2, "even": { "kind": "solid", "name": "Podzol" }, "odd": { "kind": "solid", "name": "Red Wool" } }""");
        var numbers = TerrainThemeJson.DeserializeMaterial(
            """{ "kind": "checker", "size": 2, "even": { "kind": "solid", "id": 3, "data": 2 }, "odd": { "kind": "solid", "id": 35, "data": 14 } }""");
        await Assert.That(TerrainThemeJson.Serialize(checker)).IsEqualTo(TerrainThemeJson.Serialize(numbers));
    }
}
