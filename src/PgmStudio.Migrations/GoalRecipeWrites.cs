using System.Data;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using PgmStudio.Geom;

namespace PgmStudio.Migrations;

/// <summary>Writes the recipe each goal of one list is built as onto the goal and into its map's layout.</summary>
/// <param name="List">The intent's list of goals.</param>
/// <param name="Old">The fields the recipe replaces.</param>
/// <param name="Read">What a stored goal is carried to, or null where it is left as it is.</param>
internal sealed record GoalRecipeWrites(string List, string[] Old, Func<JsonSpan, Fold, GoalRecipeWrites.Carried?> Read)
{
    /// <summary>A goal's recipe, null where the studio built none, and the column a copy moves to.</summary>
    public sealed record Carried(LegacyGoals.Recipe? Recipe, Column? Origin);

    /// <summary>Carries every stored intent, layout and composed board.</summary>
    public void Apply(IDbConnection conn, IDbTransaction tx)
    {
        var held = new Dictionary<string, Dictionary<string, JsonObject>>(StringComparer.Ordinal);
        StoredJson.RewriteMapsWhole(conn, tx, $"\"{List}\"", slug => document =>
        {
            if (!held.TryGetValue(slug, out var recipes)) held[slug] = recipes = new(StringComparer.Ordinal);
            Gather(document, recipes);
            return null;
        });
        var renamed = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        StoredJson.RewriteMapsWhole(conn, tx, "\"", slug => document =>
        {
            if (held.TryGetValue(slug, out var recipes))
            {
                if (!renamed.TryGetValue(slug, out var names)) renamed[slug] = names = new(StringComparer.Ordinal);
                TakeNames(document, recipes, names);
            }
            return null;
        });
        StoredJson.RewriteMapsWhole(conn, tx, "\"", slug => document =>
        {
            var names = renamed.GetValueOrDefault(slug);
            return StoredJson.Carry(document, (root, edits) => Goals(root, edits, names))
                ?? (held.GetValueOrDefault(slug) is { } recipes ? Held(document, recipes, names) : null);
        });
        Composed(conn, tx);
    }

    /// <summary>Adds the recipe of every goal of an intent document to <paramref name="recipes"/>.</summary>
    public void Gather(byte[] document, Dictionary<string, JsonObject> recipes) =>
        StoredJson.Carry(document, (root, _) =>
        {
            foreach (var goal in Unnamed(root))
                if (Read(goal, StoredSymmetry.OfIntent(root, Fold.None))?.Recipe is { } recipe)
                    recipes[recipe.Name] = recipe.Stated;
        });

    /// <summary>Carries the goals of one stored intent document.</summary>
    public void Goals(JsonSpan root, JsonEdits edits, IReadOnlyDictionary<string, string>? names = null)
    {
        var fold = StoredSymmetry.OfIntent(root, Fold.None);
        foreach (var goal in Unnamed(root))
        {
            if (Read(goal, fold) is not { } carried) continue;
            var added = "";
            if (carried.Recipe is { } recipe)
            {
                added = $"\"recipe\":{JsonSerializer.Serialize(names?.GetValueOrDefault(recipe.Name) ?? recipe.Name)},";
                if (recipe.Material is { } counted)
                {
                    if (goal.Member("materials")?.Value is { } material) edits.Restate(material, counted);
                    else added += $"\"materials\":{JsonSerializer.Serialize(counted)},";
                }
            }
            if (carried.Origin is { } origin)
            {
                Set(edits, goal.Member("x")!.Value, origin.X);
                Set(edits, goal.Member("z")!.Value, origin.Z);
            }
            if (added.Length > 0) edits.Insert(goal.Start + 1, goal.Members.Any(member => !Old.Contains(member.Name)) ? added : added.TrimEnd(','));
            edits.Remove(goal, Old);
        }
    }

    /// <summary>The column a copy of a goal stands its recipe on, where that is another than its own.</summary>
    public static Column? Moved(JsonSpan goal, Fold fold, (int Width, int Depth) sides)
    {
        var image = StoredSymmetry.Stamp(goal)?.Image ?? 0;
        if (image == 0 || goal.Member("x")?.Value.Number is not { } x || goal.Member("z")?.Value.Number is not { } z) return null;
        var at = Column.Holding(x, z);
        var origin = fold.Middle(ColumnRect.FromSize(at.X, at.Z, 1, 1).Middle(sides.Width, sides.Depth), image);
        return origin != at ? origin : null;
    }

    private static void Set(JsonEdits edits, JsonSpan value, int number) =>
        edits.Replace(value, number.ToString(CultureInfo.InvariantCulture));

    private IEnumerable<JsonSpan> Unnamed(JsonSpan root) =>
        root.IsObject && root.Member(List)?.Value is { IsArray: true } list
            ? list.Items.Where(goal => goal.IsObject && goal.Member("recipe") is null)
            : [];

    /// <summary>Takes a free name in <paramref name="names"/> for every recipe a layout document holds under its name
    /// with other blocks.</summary>
    private static void TakeNames(byte[] document, IReadOnlyDictionary<string, JsonObject> recipes, Dictionary<string, string> names)
    {
        if (Parsed(document)?["dressing"] is not JsonObject dressing || dressing["recipes"] is not JsonObject own) return;
        foreach (var (name, recipe) in recipes)
        {
            if (names.ContainsKey(name) || own[name] is not { } taken || JsonNode.DeepEquals(taken, recipe)) continue;
            var free = $"{name}-2";
            for (var next = 3; recipes.ContainsKey(free) || own[free] is { } other && !JsonNode.DeepEquals(other, recipe); next++)
                free = $"{name}-{next}";
            names[name] = free;
        }
    }

    /// <summary>The layout with the recipes it lacks written in, or null where nothing is written.</summary>
    private static byte[]? Held(byte[] document, IReadOnlyDictionary<string, JsonObject> recipes,
        IReadOnlyDictionary<string, string>? names = null)
    {
        if (Parsed(document) is not { } layout || layout["layers"] is null && layout["setup"] is null) return null;
        var dressing = layout["dressing"] as JsonObject;
        if (dressing is null) layout["dressing"] = dressing = new JsonObject();
        var stored = dressing["recipes"] as JsonObject;
        if (stored is null) dressing["recipes"] = stored = new JsonObject();
        var written = false;
        foreach (var (held, recipe) in recipes)
        {
            var name = names?.GetValueOrDefault(held) ?? held;
            if (stored[name] is not null) continue;
            stored[name] = recipe.DeepClone();
            written = true;
        }
        return written ? Encoding.UTF8.GetBytes(layout.ToJsonString()) : null;
    }

    private void Composed(IDbConnection conn, IDbTransaction tx)
    {
        var boards = new List<(long Id, string Layout, string Intent)>();
        using (var select = StoredJson.Command(conn, tx,
                   "SELECT id, layout_json, intent_json FROM composed_board WHERE INSTR(intent_json, @needle) > 0", [("@needle", $"\"{List}\"")]))
        using (var reader = select.ExecuteReader())
            while (reader.Read()) boards.Add((reader.GetInt64(0), reader.GetString(1), reader.GetString(2)));
        foreach (var (id, layout, intent) in boards)
        {
            var recipes = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
            Gather(Encoding.UTF8.GetBytes(intent), recipes);
            var names = new Dictionary<string, string>(StringComparer.Ordinal);
            TakeNames(Encoding.UTF8.GetBytes(layout), recipes, names);
            if (StoredJson.Carry(Encoding.UTF8.GetBytes(intent), (root, edits) => Goals(root, edits, names)) is { } carried)
                StoredJson.Run(conn, tx, "UPDATE composed_board SET intent_json = @text WHERE id = @id",
                    ("@text", Encoding.UTF8.GetString(carried)), ("@id", id));
            if (Held(Encoding.UTF8.GetBytes(layout), recipes, names) is { } drawn)
                StoredJson.Run(conn, tx, "UPDATE composed_board SET layout_json = @text WHERE id = @id",
                    ("@text", Encoding.UTF8.GetString(drawn)), ("@id", id));
        }
    }

    private static JsonObject? Parsed(byte[] document)
    {
        try { return JsonNode.Parse(Encoding.UTF8.GetString(document)) as JsonObject; }
        catch (JsonException) { return null; }
    }
}
