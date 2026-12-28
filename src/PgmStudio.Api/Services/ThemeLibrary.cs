using System.Text.Json;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Contracts;
using PgmStudio.Data.Schema;

namespace PgmStudio.Api.Services;

/// <summary>The library's themes: row to theme and back, and their cards.</summary>
public static class ThemeLibrary
{
    /// <summary>The theme a row holds.</summary>
    public static TerrainTheme ThemeOf(ThemeRow row) => new() { Paint = JsonSerializer.Deserialize<List<PaintRuleJson>>(row.Rules) ?? [] };

    /// <summary>The row that holds some rules under a name.</summary>
    public static ThemeRow RowOf(string name, IReadOnlyList<PaintRuleJson> paint) => new() { Name = name, Rules = JsonSerializer.Serialize(paint) };

    /// <summary>A theme as its editor opens it.</summary>
    public static PaintDetail ToDetail(ThemeRow row) => new(row.Id, row.Name, JsonSerializer.Deserialize<JsonElement>(row.Rules), Seeded: row.SeedKey is not null);

    /// <summary>The card of a theme: the sample plateau it paints.</summary>
    public static LibraryCard CardOf(ThemeRow row, PictureSprites sprites) => new(Drawings.Name($"card/theme/{sprites.Identity}", row.Rules), LibraryCard.Sprites,
        () => StylePreview.ThemeCardImage(ThemeOf(row), sprites.Set));

    /// <summary>A pattern's params in the one form two equal patterns share, or as they are where they cannot be read.</summary>
    public static string ContentOf(string paramsJson)
    {
        try { return TerrainThemeJson.Serialize(TerrainThemeJson.DeserializeMaterial(paramsJson)); }
        catch { return paramsJson; }
    }
}
