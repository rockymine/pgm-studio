using System.Text.Json;
using System.Text.Json.Nodes;
using PgmStudio.Geom;
using PgmStudio.Build.Recipes.Destroyables;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>The recipes of blocks an intent's goals name, looked up in the layout and then in the studio's library.</summary>
public static class GoalRecipes
{
    /// <summary>The intent with each goal holding the blocks of the recipe it names.</summary>
    public static MapIntent Resolved(MapIntent intent, string? layoutJson)
    {
        if (intent.Destroyables is not { Count: > 0 } goals) return intent;
        var own = Of(layoutJson);
        var fold = intent.Symmetry ?? Fold.None;
        GoalRecipe? Held(string? name, int image) =>
            name is not null && (own.GetValueOrDefault(name) ?? GoalLibrary.Find(name)) is { } parts
                ? new GoalRecipe(parts, fold.Frames[image % fold.Order].Turn) : null;
        return intent with { Destroyables = [.. goals.Select(goal => goal with { Shape = Held(goal.Recipe, goal.Stamp.Image) })] };
    }

    /// <summary>Copies every recipe the goals name into the layout, writing a material its blocks lack into the
    /// copy.</summary>
    /// <param name="layoutJson">The map's layout.</param>
    /// <param name="intent">The intent about to be stored.</param>
    /// <param name="stored">The intent it replaces, or null.</param>
    /// <returns>The new layout, null where unchanged, and the intent.</returns>
    public static (string? Layout, MapIntent Intent) Copied(string layoutJson, MapIntent intent, MapIntent? stored)
    {
        if (intent.Destroyables is not { Count: > 0 } stated || Parsed(layoutJson) is not JsonObject layout) return (null, intent);
        var dressing = layout["dressing"] as JsonObject ?? [];
        var recipes = dressing["recipes"] as JsonObject ?? [];
        var before = (stored?.Destroyables ?? []).GroupBy(goal => goal.Id).ToDictionary(held => held.Key, held => held.First());
        var goals = stated.ToList();
        var written = false;

        for (var at = 0; at < goals.Count; at++)
        {
            var goal = goals[at];
            if (goal.Box is not null || goal.Recipe is not { } name) continue;
            if (recipes[name] is null)
            {
                if (GoalLibrary.Find(name) is not { } library) continue;
                recipes[name] = Stated(library);
                written = true;
            }

            if (recipes[name] is not JsonObject recipe || !DestroyableBlocks.IsBuildable(goal.Materials)) continue;
            var wanted = DestroyableBlocks.BlockId(goal.Materials);
            var built = Ids(recipe).Where(id => Counting.ContainsKey(id)).ToList();
            if (built.Count == 0 || built.Contains(wanted)) continue;

            var was = before.GetValueOrDefault(goal.Id);
            if (was is not null && was.Recipe != name && was.Materials == goal.Materials)
            {
                goals[at] = goal with { Materials = Counting[built.GroupBy(id => id).MaxBy(held => held.Count())!.Key] };
                continue;
            }

            var counted = was is not null && built.Contains(DestroyableBlocks.BlockId(was.Materials))
                ? DestroyableBlocks.BlockId(was.Materials) : built.GroupBy(id => id).MaxBy(held => held.Count())!.Key;
            var recoloured = Recoloured(recipe, counted, wanted);
            if (goals.Any(other => other.Recipe == name && DestroyableBlocks.BlockId(other.Materials) != wanted))
            {
                var fork = $"{name}-{Counting[wanted].Replace(' ', '-')}";
                for (var next = 2; recipes[fork] is { } taken && !JsonNode.DeepEquals(taken, recoloured); next++)
                    fork = $"{name}-{Counting[wanted].Replace(' ', '-')}-{next}";
                recipes[fork] = recoloured;
                goals[at] = goal with { Recipe = fork, Shape = null };
            }
            else recipes[name] = recoloured;
            written = true;
        }

        intent = intent with { Destroyables = goals };
        if (!written) return (null, intent);
        if (recipes.Parent is null) dressing["recipes"] = recipes;
        if (dressing.Parent is null) layout["dressing"] = dressing;
        return (layout.ToJsonString(), intent);
    }

    private static readonly IReadOnlyDictionary<int, string> Counting =
        DestroyableMaterials.All.ToDictionary(Blocks.IdOf, word => word);

    private static JsonObject Stated(IReadOnlyList<StatedPart> parts) => new()
    {
        ["kind"] = StatedRecipes.Kind,
        ["parts"] = JsonSerializer.SerializeToNode(parts, DressingJson.Options),
    };

    private static IEnumerable<int> Ids(JsonObject recipe) => Rows(recipe).Select(row => row[3]!.GetValue<int>());

    private static IEnumerable<JsonArray> Rows(JsonObject recipe) =>
        (recipe["parts"] as JsonArray ?? []).OfType<JsonObject>()
            .SelectMany(part => part["blocks"] as JsonArray ?? []).OfType<JsonArray>().Where(row => row.Count >= 5);

    private static JsonObject Recoloured(JsonObject recipe, int from, int to)
    {
        var made = recipe.DeepClone().AsObject();
        foreach (var row in Rows(made).Where(row => row[3]!.GetValue<int>() == from))
            (row[3], row[4]) = (to, 0);
        return made;
    }

    /// <summary>The recipes of blocks a layout states, by name; none where the text is no JSON object.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<StatedPart>> Of(string? layoutJson)
    {
        var held = new Dictionary<string, IReadOnlyList<StatedPart>>(StringComparer.Ordinal);
        if (Parsed(layoutJson)?["dressing"] is not JsonObject dressing || dressing["recipes"] is not JsonObject recipes) return held;
        foreach (var (name, recipe) in recipes)
            if (recipe is JsonObject stated && stated["kind"].Word() == StatedRecipes.Kind
                && stated["parts"]?.Deserialize<IReadOnlyList<StatedPart>>(DressingJson.Options) is { } parts)
                held[name] = parts;
        return held;
    }

    private static JsonNode? Parsed(string? layoutJson)
    {
        try { return string.IsNullOrEmpty(layoutJson) ? null : JsonNode.Parse(layoutJson); }
        catch (JsonException) { return null; }
    }
}
