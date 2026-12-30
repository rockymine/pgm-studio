using System.Text.Json;
using System.Text.Json.Nodes;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>The recipes of blocks an intent's goals name, looked up in the layout and then in the studio's library.</summary>
public static class GoalRecipes
{
    /// <summary>The intent with each goal holding the blocks of its recipe, as it is stored.</summary>
    public static MapIntent Resolved(MapIntent intent, string? layoutJson)
    {
        if (intent.Destroyables is not { Count: > 0 } && intent.Cores is not { Count: > 0 }) return intent;
        var (layout, named) = Copied(layoutJson ?? "{}", intent);
        var own = Of(layout ?? layoutJson);
        var fold = intent.Symmetry ?? Fold.None;
        GoalRecipe? Held(string? name, int image) =>
            name is not null && (own.GetValueOrDefault(name) ?? GoalLibrary.Find(name)) is { } parts
                ? new GoalRecipe(parts, fold.Frames[image % fold.Order].Turn) : null;
        return intent with
        {
            Destroyables = intent.Destroyables is { } monuments
                ? [.. monuments.Select((goal, at) => goal with { Shape = Held(named.Destroyables![at].Recipe, goal.Stamp.Image) ?? goal.Shape })] : null,
            Cores = intent.Cores is { } cores ? [.. cores.Select(core => core with { Shape = Held(core.Recipe, core.Stamp.Image) ?? core.Shape })] : null,
        };
    }

    /// <summary>Copies the goals' recipes into the layout, and a library form in another material under its own
    /// name.</summary>
    /// <param name="layoutJson">The map's layout.</param>
    /// <param name="intent">The intent about to be stored.</param>
    /// <returns>The new layout, null where unchanged, and the intent.</returns>
    public static (string? Layout, MapIntent Intent) Copied(string layoutJson, MapIntent intent)
    {
        var stated = intent.Destroyables ?? [];
        if (stated.Count == 0 && intent.Cores is not { Count: > 0 } || Parsed(layoutJson) is not JsonObject layout) return (null, intent);
        var dressing = layout["dressing"] as JsonObject ?? [];
        var recipes = dressing["recipes"] as JsonObject ?? [];
        var goals = stated.ToList();
        var written = false;

        foreach (var core in (intent.Cores ?? []).Where(core => core.Box is null))
        {
            if (core.Recipe is not { } name || recipes[name] is not null || GoalLibrary.Find(name) is not { } library) continue;
            recipes[name] = Stated(library);
            written = true;
        }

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

            if (recipes[name] is not JsonObject recipe || goal.Materials is not { } material || !Offered.TryGetValue(material, out var wanted)
                || Ids(recipe).Contains(wanted) || FormOf(name, recipe) is not var (form, parts, own)) continue;
            var made = wanted == own ? Stated(parts) : Recoloured(Stated(parts), own, wanted);
            var copy = wanted == own ? form : $"{form}-{material.Replace(' ', '-')}";
            var free = copy;
            for (var next = 2; recipes[free] is { } taken && !JsonNode.DeepEquals(taken, made); next++) free = $"{copy}-{next}";
            recipes[free] = made;
            goals[at] = goal with { Recipe = free, Shape = null };
            written = true;
        }

        if (intent.Destroyables is not null) intent = intent with { Destroyables = goals };
        if (!written) return (null, intent);
        if (recipes.Parent is null) dressing["recipes"] = recipes;
        if (dressing.Parent is null) layout["dressing"] = dressing;
        return (layout.ToJsonString(), intent);
    }

    private static readonly IReadOnlyDictionary<string, int> Offered =
        DestroyableMaterials.All.ToDictionary(word => word, Blocks.IdOf);

    private static (string Name, IReadOnlyList<StatedPart> Parts, int Own)? FormOf(string held, JsonObject recipe)
    {
        foreach (var (name, parts) in GoalLibrary.All)
        {
            if (held != name && !held.StartsWith($"{name}-", StringComparison.Ordinal)) continue;
            var own = new GoalRecipe(parts).Cells.Where(row => row.Id != Blocks.Bedrock).GroupBy(row => row.Id).MaxBy(held => held.Count())!.Key;
            var form = Stated(parts);
            if (JsonNode.DeepEquals(recipe, form) || Offered.Values.Any(id => JsonNode.DeepEquals(recipe, Recoloured(form, own, id))))
                return (name, parts, own);
        }
        return null;
    }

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
