using System.Text.Json;
using System.Text.Json.Serialization;
using PgmStudio.Build.Paint;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Place;
using PgmStudio.Build.Reading;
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

    private const string Resource = "library/standard-pieces.json";

    private static readonly Lazy<IReadOnlyDictionary<string, BlocksRecipe>> Stock = new(() =>
    {
        using var stream = typeof(StandardForms).Assembly.GetManifestResourceStream(Resource)!;
        return JsonSerializer.Deserialize<Dictionary<string, BlocksRecipe>>(stream, JsonSerializerOptions.Web)!;
    });

    /// <summary>Each standard piece and its form.</summary>
    public static IReadOnlyList<StandardForm> All =>
    [
        new(StandardPieces.GoalMarker, Stock.Value[Marker(MarkerSeat.Size, MarkerSeat.Size)], TeamColour),
        new(StandardPieces.Observer, Stock.Value[StandardPieces.Observer], []),
        new(StandardPieces.SpawnPoint, Stock.Value[Pad(SpawnPad.Centred)], TeamColour),
        new(StandardPieces.WoolSpawn, Stock.Value[Pad(SpawnPad.Centred)], TeamColour),
    ];

    /// <summary>The library's name for the marker over <paramref name="width"/> by <paramref name="depth"/> columns.</summary>
    public static string Marker(int width, int depth) => $"{StandardPieces.GoalMarker} {width}x{depth}";

    /// <summary>The library's name for the pad <paramref name="size"/> blocks square.</summary>
    public static string Pad(int size) => $"pad {size}";

    /// <summary>A library recipe as laid, its wool and its blocks swapped where given.</summary>
    public static Stamp Laid(string name, BlockState? wool = null, BlockState? material = null) =>
        new([.. Stock.Value[name].Parts.Select(part => StatedRecipe.Part(part.Name, StatedRecipe.Laid(part.Cells).Select(block =>
            (material ?? (block.Id == Blocks.Wool ? wool : null)) is { } as_ ? block with { Id = as_.Id, Data = as_.Data } : block), part.Contents))]);
}
