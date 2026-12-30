using System.Data;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentMigrator;
using PgmStudio.Geom;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Turns each stored monument's <c>style</c>, <c>size</c> and <c>core</c> into a <c>recipe</c> that is
/// written into the layout.</summary>
[Migration(169, "A monument states the recipe of blocks it is built of")]
public sealed class M0169_GoalsStateRecipes : Migration
{
    private static readonly string[] Old = ["style", "size", "core"];

    /// <inheritdoc/>
    public override void Up() => Execute.WithConnection((conn, tx) =>
    {
        var held = new Dictionary<string, Dictionary<string, JsonObject>>(StringComparer.Ordinal);
        StoredJson.RewriteMapsWhole(conn, tx, "\"destroyables\"", slug => document =>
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
    });

    /// <inheritdoc/>
    public override void Down() { }

    /// <summary>Adds the recipe of every monument of an intent document to <paramref name="recipes"/>.</summary>
    internal static void Gather(byte[] document, Dictionary<string, JsonObject> recipes) =>
        StoredJson.Carry(document, (root, _) =>
        {
            foreach (var goal in Monuments(root))
                if (Read(goal, StoredSymmetry.OfIntent(root, Fold.None))?.Recipe is { } recipe)
                    recipes[recipe.Name] = recipe.Stated;
        });

    /// <summary>Takes a free name in <paramref name="names"/> for every recipe a layout document holds under its name
    /// with other blocks.</summary>
    internal static void TakeNames(byte[] document, IReadOnlyDictionary<string, JsonObject> recipes, Dictionary<string, string> names)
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

    /// <summary>Carries the monuments of one stored intent document.</summary>
    internal static void Goals(JsonSpan root, JsonEdits edits, IReadOnlyDictionary<string, string>? names = null)
    {
        var fold = StoredSymmetry.OfIntent(root, Fold.None);
        foreach (var goal in Monuments(root))
        {
            if (Read(goal, fold) is not { } carried) continue;
            var added = "";
            if (carried.Recipe is { } recipe)
            {
                added = $"\"recipe\":{JsonSerializer.Serialize(names?.GetValueOrDefault(recipe.Name) ?? recipe.Name)},";
                if (goal.Member("materials")?.Value is { } material) edits.Restate(material, recipe.Material);
                else added += $"\"materials\":{JsonSerializer.Serialize(recipe.Material)},";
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

    private static void Set(JsonEdits edits, JsonSpan value, int number) =>
        edits.Replace(value, number.ToString(CultureInfo.InvariantCulture));

    private static IEnumerable<JsonSpan> Monuments(JsonSpan root) =>
        root.IsObject && root.Member("destroyables")?.Value is { IsArray: true } list
            ? list.Items.Where(goal => goal.IsObject && goal.Member("recipe") is null)
            : [];

    private sealed record Carried(LegacyGoals.Recipe? Recipe, Column? Origin);

    private static Carried? Read(JsonSpan goal, Fold fold)
    {
        if (goal.Member("box")?.Value is { IsObject: true }) return new(null, null);

        var image = StoredSymmetry.Stamp(goal)?.Image ?? 0;
        var back = fold.ImageTurn(image).Inverse();
        var style = goal.Member("style")?.Value.Text;
        var size = Sized(goal.Member("size")?.Value);
        var core = Sized(goal.Member("core")?.Value);
        var recipe = LegacyGoals.Monument(style, Turned(size, back), Turned(core, back), goal.Member("materials")?.Value.Text);
        if (recipe is null) return new(null, null);

        Column? moved = null;
        if (image != 0 && goal.Member("x")?.Value.Number is { } x && goal.Member("z")?.Value.Number is { } z)
        {
            var (width, depth) = Sides(style, size);
            var at = Column.Holding(x, z);
            var origin = fold.Middle(ColumnRect.FromSize(at.X, at.Z, 1, 1).Middle(width, depth), image);
            if (origin != at) moved = origin;
        }
        return new(recipe, moved);
    }

    private static (int Width, int Depth) Sides(string? style, BlockSize? size) => size is { } stated
        ? (stated.Width, stated.Depth)
        : (style?.ToLowerInvariant()) switch { "cube-3" => (3, 3), "cube-4" => (4, 4), _ => (1, 1) };

    private static BlockSize? Turned(BlockSize? size, Turn turn)
    {
        if (size is not { } stated) return null;
        var (width, depth) = turn.Extent(stated.Width, stated.Depth);
        return stated with { Width = width, Depth = depth };
    }

    private static BlockSize? Sized(JsonSpan? size) => size is { IsObject: true }
        ? new BlockSize(Side(size, "width"), Side(size, "height"), Side(size, "depth"))
        : null;

    private static int Side(JsonSpan size, string name) => (int)(size.Member(name)?.Value.Integer ?? 0);

    /// <summary>The layout with the recipes it lacks written in, or null where nothing is written.</summary>
    internal static byte[]? Held(byte[] document, IReadOnlyDictionary<string, JsonObject> recipes,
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

    private static void Composed(IDbConnection conn, IDbTransaction tx)
    {
        var boards = new List<(long Id, string Layout, string Intent)>();
        using (var select = StoredJson.Command(conn, tx,
                   "SELECT id, layout_json, intent_json FROM composed_board WHERE INSTR(intent_json, @needle) > 0", [("@needle", "\"destroyables\"")]))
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
