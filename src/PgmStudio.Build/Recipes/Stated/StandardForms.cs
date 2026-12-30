using System.Text.Json;
using System.Text.Json.Serialization;
using PgmStudio.Build.Paint;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Place;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Recipes.Markers;
using PgmStudio.Build.Recipes.Pads;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.Stated;

/// <summary>A standard piece's own form, as a recipe to copy.</summary>
/// <param name="For">The standard piece, a <see cref="StandardPieces"/> word.</param>
/// <param name="Recipe">Its blocks in white wool, the piece's point at 0, 0, 0.</param>
/// <param name="Paint">The rules that give the wool the team's colour.</param>
public sealed record StandardForm([property: JsonPropertyName("for")] string For, PieceRecipe Recipe, IReadOnlyList<PaintRuleJson> Paint);

/// <summary>The standard forms a map's recipes can start from.</summary>
public static class StandardForms
{
    private const string White = "white";

    private static readonly IReadOnlyList<PaintRuleJson> TeamColour =
    [
        new()
        {
            Id = "team colour", Masks = [],
            Material = JsonSerializer.SerializeToElement<TerrainMaterial>(
                new TeamTintedMaterial(Blocks.Wool, new SolidMaterial(Blocks.Wool)), TerrainThemeJson.Options),
        },
    ];

    /// <summary>Each standard piece and its form.</summary>
    public static IReadOnlyList<StandardForm> All =>
    [
        new(StandardPieces.GoalMarker, RecipeOf(MarkerRecipe.Build(new MarkerSettings(White))), TeamColour),
        new(StandardPieces.Observer, new BlocksRecipe
        {
            Parts = [new StatedPart(StampParts.Floor, [.. from x in new[] { -1, 0 } from z in new[] { -1, 0 } select new[] { x, 0, z, Blocks.Bedrock, 0 }])],
        }, []),
        new(StandardPieces.SpawnPoint, RecipeOf(PadRecipe.Build(new PadSettings(SpawnPad.Centred, White), null)), TeamColour),
    ];

    private static BlocksRecipe RecipeOf(Stamp built) => new()
    {
        Parts = [.. built.Parts.OfType<StampPart>().Select(part => new StatedPart(part.Name,
            [.. part.Blocks.Select(block => new[] { block.X, block.Y, block.Z, block.Id, block.Data })]))],
    };
}
