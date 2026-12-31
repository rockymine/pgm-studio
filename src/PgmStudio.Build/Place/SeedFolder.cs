using PgmStudio.Intent;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Paint;
using PgmStudio.Geom;

namespace PgmStudio.Build.Place;

/// <summary>What a fresh library holds, read from the project's folder Library, each entry in its own document's form.</summary>
public static class SeedFolder
{
    private const string Prefix = "library/";

    /// <summary>The patterns, under the names they describe themselves by, the author's own ground patterns
    /// first. Every pattern a seeded house or theme lays is one of these.</summary>
    public static IReadOnlyList<(string Name, TerrainMaterial Material)> Patterns => patterns.Value;

    /// <summary>The terrain finishes, by name.</summary>
    public static IReadOnlyList<(string Name, TerrainTheme Theme)> Themes => themes.Value;

    /// <summary>The forms of houses, by name.</summary>
    public static IReadOnlyList<(string Name, HouseStyle Style)> Houses => houses.Value;

    /// <summary>The paints of houses, by name.</summary>
    public static IReadOnlyList<(string Name, IReadOnlyList<PaintRuleJson> Rules)> HousePaints => housePaints.Value;

    /// <summary>The boulder recipes, by name.</summary>
    public static IReadOnlyList<(string Name, BoulderStyle Style)> Boulders => boulders.Value;

    /// <summary>The chest loadouts, by name.</summary>
    public static IReadOnlyList<(string Name, IReadOnlyList<ChestItem> Items)> Loadouts => loadouts.Value;

    /// <summary>One loadout by name; throws for a name the folder does not hold.</summary>
    public static IReadOnlyList<ChestItem> Loadout(string name) => Loadouts.Single(loadout => loadout.Name == name).Items;

    /// <summary>The kits, by name.</summary>
    public static IReadOnlyList<(string Name, KitIntent Kit)> Kits => kits.Value;

    /// <summary>The copied trees: the world they were cut from, and each tree with the foot it stood on there.</summary>
    public static CutTrees Trees => trees.Value;

    /// <summary>The ground every preview stands its sample on: grass over dirt, mottled.</summary>
    public static TerrainTheme Meadow => Theme("meadow");

    /// <summary>One theme by name; throws for a name the folder does not hold.</summary>
    public static TerrainTheme Theme(string name) => Themes.Single(theme => theme.Name == name).Theme;

    /// <summary>One paint of a house by name; throws for a name the folder does not hold.</summary>
    public static IReadOnlyList<PaintRuleJson> HousePaint(string name) => HousePaints.Single(paint => paint.Name == name).Rules;

    /// <summary>One house by name; throws for a name the folder does not hold.</summary>
    public static HouseStyle House(string name) => Houses.Single(house => house.Name == name).Style;

    private static readonly Lazy<IReadOnlyList<(string, TerrainMaterial)>> patterns = new(() =>
        [.. Named(Read("patterns.json")).Select(entry => (entry.Name, TerrainThemeJson.DeserializeMaterial(entry.Json)))]);

    private static readonly Lazy<IReadOnlyList<(string, TerrainTheme)>> themes = new(() =>
        [.. Files("themes/").Select(file => (file.Name, TerrainThemeJson.Deserialize(file.Json)))]);

    private static readonly Lazy<IReadOnlyList<(string, HouseStyle)>> houses = new(() =>
        [.. Files("houses/").Select(file => (file.Name, HouseStyleJson.Deserialize(file.Json)))]);

    private static readonly Lazy<IReadOnlyList<(string, IReadOnlyList<PaintRuleJson>)>> housePaints = new(() =>
        [.. Files("house-paints/").Select(file => (file.Name, (IReadOnlyList<PaintRuleJson>)System.Text.Json.JsonSerializer.Deserialize<List<PaintRuleJson>>(file.Json)!))]);

    private static readonly Lazy<IReadOnlyList<(string, BoulderStyle)>> boulders = new(() =>
        [.. Named(Read("boulders.json")).Select(entry => (entry.Name, (BoulderStyle)Style(entry.Json)))]);

    private static readonly Lazy<IReadOnlyList<(string, IReadOnlyList<ChestItem>)>> loadouts = new(() =>
        [.. Named(Read("loadouts.json")).Select(entry => (entry.Name,
            JsonSerializer.Deserialize<IReadOnlyList<ChestItem>>(entry.Json, DressingJson.Options)
            ?? throw new InvalidDataException("a seeded loadout is null")))]);

    private static readonly Lazy<IReadOnlyList<(string, KitIntent)>> kits = new(() =>
        [.. Named(Read("kits.json")).Select(entry => (entry.Name,
            KitText.Read(entry.Json) ?? throw new InvalidDataException("a seeded kit is null")))]);

    private static readonly Lazy<CutTrees> trees = new(() =>
    {
        var cut = JsonNode.Parse(Read("trees.json"))!.AsObject();
        return new CutTrees(
            cut["world"]!.GetValue<string>(),
            [.. cut["trees"]!.AsObject().Select(entry =>
            {
                var foot = entry.Value!["foot"]!.AsArray().Select(axis => axis!.GetValue<int>()).ToArray();
                return new CutTree(entry.Key, (foot[0], foot[1], foot[2]),
                    entry.Value["body"]!.Deserialize<int[][]>(DressingJson.Options)!, entry.Value["builder"]?.GetValue<string>());
            })]);
    });

    private static PieceRecipe Style(string json)
        => JsonSerializer.Deserialize<PieceRecipe>(json, DressingJson.Options)
           ?? throw new InvalidDataException("a seeded recipe is null");

    /// <summary>A document whose members are entries, in the order it states them.</summary>
    private static IEnumerable<(string Name, string Json)> Named(string json)
        => JsonNode.Parse(json)!.AsObject().Select(entry => (entry.Key, entry.Value!.ToJsonString()));

    private static IEnumerable<(string Name, string Json)> Files(string folder)
        => Assembly.GetManifestResourceNames()
            .Where(resource => resource.StartsWith(Prefix + folder, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(resource => (resource[(Prefix + folder).Length..^".json".Length], ReadResource(resource)));

    private static string Read(string file) => ReadResource(Prefix + file);

    private static string ReadResource(string resource)
    {
        using var stream = Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidDataException($"the seed folder holds no {resource}");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static Assembly Assembly => typeof(SeedFolder).Assembly;
}

/// <summary>The trees one world was cut into, each under its name with the foot it stood on.</summary>
public sealed record CutTrees(string World, IReadOnlyList<CutTree> Trees);

/// <summary>One tree cut out of a world.</summary>
/// <param name="Name">Its name in the library.</param>
/// <param name="Foot">The foot it stood on.</param>
/// <param name="Body">Its blocks as <c>[x, y, z, id, data]</c> rows round that foot.</param>
/// <param name="Builder">Who built it, or null.</param>
public sealed record CutTree(string Name, BlockPlace Foot, int[][] Body, string? Builder);
