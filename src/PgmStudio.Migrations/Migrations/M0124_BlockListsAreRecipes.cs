using System.Text.Json;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every schematic and copied tree becomes a recipe of the same blocks, and a piece of kind schematic an object.</summary>
[Migration(124, "Block lists are recipes")]
public sealed class M0124_BlockListsAreRecipes : Migration
{
    private const int Air = 0, Leaves = 18, Leaves2 = 161;

    public override void Up() => Execute.WithConnection((conn, tx) =>
    {
        foreach (var word in (string[])["schematic", "copied", "Copied", "template", "Template"])
            StoredJson.Rewrite(conn, tx, $"\"{word}\"", CarryRecipes);

        var trees = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var select = StoredJson.Command(conn, tx, "SELECT id, name FROM tree_style WHERE form = 'copied'", []))
        using (var reader = select.ExecuteReader())
            while (reader.Read()) trees.UnionWith([$"{reader.GetInt64(0)}", reader.GetString(1)]);
        StoredJson.Rewrite(conn, tx, "\"library\"", (document, edits) => CarryNames(document, edits, trees));
    });

    public override void Down() { }

    internal static void CarryRecipes(JsonSpan document, JsonEdits edits)
    {
        foreach (var holder in document.Objects())
        {
            if (holder.Member("unit") is not null) CarryKind(holder, edits);
            foreach (var thing in (holder.Member("things")?.Value.Items ?? []).Where(item => item.IsObject)) CarryKind(thing, edits);
            foreach (var grown in (holder.Member("styles")?.Value.Members ?? []).Select(style => style.Value).Concat(holder.Member("props")?.Value.Items ?? [])
                .Where(tree => tree.IsObject && WordOf(tree, "kind") == "tree" && IsForm(tree, "template")))
                edits.Remove(grown, ["form"]);
            var carried = new HashSet<string>(StringComparer.Ordinal);
            foreach (var style in (holder.Member("styles")?.Value.Members ?? []).Where(style => HoldsBlocks(style.Value)))
            {
                carried.Add(style.Name);
                Restate(style.Value, edits, RecipeOf(style.Value));
            }
            foreach (var prop in (holder.Member("props")?.Value.Items ?? []).Where(item => item.IsObject))
            {
                if (WordOf(prop, "style") is { } key && (carried.Contains(key) || WordOf(prop, "kind") == "schematic")) edits.Restate(prop.Member("kind")!.Value, "recipe");
                else if (WordOf(prop, "style") is null && HoldsBlocks(prop)) Inline(prop, edits);
            }
        }
    }

    internal static void CarryNames(JsonSpan document, JsonEdits edits, IReadOnlySet<string> copiedTrees)
    {
        foreach (var holder in document.Objects())
        {
            var named = (holder.Member("styles")?.Value.Members ?? []).Where(style => WordOf(style.Value, "kind") is null or "tree"
                    && style.Value.Member("library")?.Value is { } library && copiedTrees.Contains(library.Text ?? $"{library.Integer}"))
                .ToDictionary(style => style.Name, style => style.Value, StringComparer.Ordinal);
            foreach (var style in named.Values.Where(style => style.Member("form") is not null)) edits.Remove(style, ["form"]);
            foreach (var prop in (holder.Member("props")?.Value.Items ?? []).Where(item => WordOf(item, "kind") == "tree" && WordOf(item, "style") is { } key && named.ContainsKey(key)))
                edits.Restate(prop.Member("kind")!.Value, "recipe");
        }
    }

    private static void CarryKind(JsonSpan piece, JsonEdits edits)
    {
        if (WordOf(piece, "kind") == "schematic") edits.Restate(piece.Member("kind")!.Value, "object");
    }

    private static bool HoldsBlocks(JsonSpan style) =>
        WordOf(style, "kind") == "schematic" || WordOf(style, "kind") == "tree" && IsForm(style, "copied") && style.Member("library") is null;

    private static bool IsForm(JsonSpan tree, string form) => string.Equals(WordOf(tree, "form"), form, StringComparison.OrdinalIgnoreCase);

    private static string? WordOf(JsonSpan holder, string name) => holder.Member(name)?.Value.Text;

    private static readonly string[] Settings =
        ["form", "species", "wood", "stems", "leader", "flow", "branchAngle", "levels", "whorled", "leafSize", "body", "cut", "builder"];

    private static void Inline(JsonSpan prop, JsonEdits edits)
    {
        edits.Insert(prop.Start + 1, $"{RecipeOf(prop)[1..^1]},");
        edits.Remove(prop, [.. Settings, "kind", .. prop.Member("height")?.Value.IsObject == true ? (string[])[] : ["height"]]);
    }

    private static string RecipeOf(JsonSpan style)
    {
        var tree = WordOf(style, "kind") == "tree" && style.Member("cut")?.Value.IsObject == true;
        var stated = new List<string> { "\"kind\":\"recipe\"", $"\"label\":\"{(tree ? "tree" : "object")}\"" };
        if (WordOf(style, "builder") is { } builder) stated.Add($"\"builder\":{JsonSerializer.Serialize(builder)}");
        if (tree) stated.Add($"\"cut\":{Raw(style.Member("cut")!.Value)}");
        var rows = (style.Member("body")?.Value.Items ?? []).Select(row => row.Items.Select(number => (int)(number.Number ?? 0)).ToArray()).ToList();
        var parts = rows.Count == 0 ? [] : tree ? PartsOf(rows) : [("body", rows)];
        stated.Add($"\"parts\":[{string.Join(",", parts.Select(part =>
            $"{{\"name\":\"{part.Name}\",\"blocks\":[{string.Join(",", part.Rows.Select(row => $"[{string.Join(",", row)}]"))}]}}"))}]");
        return $"{{{string.Join(",", stated)}}}";
    }

    private static List<(string Name, List<int[]> Rows)> PartsOf(List<int[]> rows)
    {
        var blocks = rows.Where(row => row.Length >= 5 && row[3] != Air).ToList();
        var foot = blocks.Select(row => row[1]).DefaultIfEmpty().Min();
        var underLeaves = blocks.Where(IsLeaf).Select(row => row[1]).DefaultIfEmpty(int.MaxValue).Min();
        var wood = blocks.Where(row => !IsLeaf(row)).Select(row => (X: row[0], Y: row[1], Z: row[2])).ToHashSet();
        string PartOf(int[] row)
        {
            if (row.Length < 5 || row[3] == Air) return "crown";
            if (row[1] == foot) return "foot";
            var stands = wood.Contains((row[0], row[1], row[2]))
                && (row[1] < underLeaves || Enumerable.Range(foot, row[1] - foot).All(y => wood.Contains((row[0], y, row[2]))));
            return stands ? "trunk" : "crown";
        }
        return [.. rows.GroupBy(PartOf).Select(part => (part.Key, part.ToList()))];
    }

    private static bool IsLeaf(int[] row) => row[3] is Leaves or Leaves2;

    private static string Raw(JsonSpan value) => value.IsObject
        ? $"{{{string.Join(",", value.Members.Select(member => $"{JsonSerializer.Serialize(member.Name)}:{Raw(member.Value)}"))}}}"
        : value.Type switch
        {
            JsonTokenType.String => JsonSerializer.Serialize(value.Text),
            JsonTokenType.Number => value.Integer is { } whole ? $"{whole}" : JsonSerializer.Serialize(value.Number),
            JsonTokenType.True => "true",
            JsonTokenType.False => "false",
            _ => "null",
        };

    private static void Restate(JsonSpan value, JsonEdits edits, string json)
    {
        edits.Cut(value.Start, value.End);
        edits.Insert(value.End, json);
    }
}
