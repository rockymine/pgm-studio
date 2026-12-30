using System.Text.Json;

namespace PgmStudio.Intent;

/// <summary>The recipes of blocks a goal can name without its map holding them.</summary>
public static class GoalLibrary
{
    private const string Resource = "library/goals.json";

    private static readonly Lazy<IReadOnlyList<(string Name, IReadOnlyList<StatedPart> Parts)>> Stock = new(() =>
    {
        using var stream = typeof(GoalLibrary).Assembly.GetManifestResourceStream(Resource)!;
        using var document = JsonDocument.Parse(stream);
        return [.. document.RootElement.EnumerateObject().Select(entry => (entry.Name,
            entry.Value.GetProperty("parts").Deserialize<IReadOnlyList<StatedPart>>(JsonSerializerOptions.Web)!))];
    });

    /// <summary>Every recipe by name, in the order the goal page offers them.</summary>
    public static IReadOnlyList<(string Name, IReadOnlyList<StatedPart> Parts)> All => Stock.Value;

    /// <summary>The names of the recipes without lava, which monuments take.</summary>
    public static IReadOnlyList<string> Monuments => [.. All.Where(entry => !Lava(entry.Parts)).Select(entry => entry.Name)];

    /// <summary>The names of the recipes with lava, which cores take.</summary>
    public static IReadOnlyList<string> Cores => [.. All.Where(entry => Lava(entry.Parts)).Select(entry => entry.Name)];

    /// <summary>The parts of the recipe <paramref name="name"/> names, or null.</summary>
    public static IReadOnlyList<StatedPart>? Find(string? name) =>
        All.FirstOrDefault(entry => entry.Name == name).Parts;

    private static bool Lava(IReadOnlyList<StatedPart> parts) => new GoalRecipe(parts).Lava > 0;
}
