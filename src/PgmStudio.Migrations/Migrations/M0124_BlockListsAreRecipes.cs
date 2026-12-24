using System.Text.Json;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>
/// Every block list is one kind of style, the recipe. A style of kind <c>schematic</c>, and a tree of form
/// <c>copied</c> without a <c>cut</c>, becomes a recipe labelled <c>object</c> with the one part <c>body</c>. A copied
/// tree with a <c>cut</c> becomes one labelled <c>tree</c> with the parts <c>foot</c>, <c>trunk</c> and <c>crown</c>.
/// Its blocks, its builder and its cut stay; the height, the species and the other settings of a grown tree, which a
/// copied one never read, go. A grown tree no longer states its form, which was always <c>template</c>. Each placement naming such a style has the kind <c>recipe</c>. A piece and a thing of
/// kind <c>schematic</c> have the kind <c>object</c>.
/// </summary>
[Migration(124, "Block lists are recipes")]
public sealed class M0124_BlockListsAreRecipes : Migration
{
    private const int Air = 0, Leaves = 18, Leaves2 = 161;

    public override void Up() => Execute.WithConnection((conn, tx) =>
    {
        StoredJson.Rewrite(conn, tx, "\"schematic\"", CarryRecipes);
        StoredJson.Rewrite(conn, tx, "\"copied\"", CarryRecipes);
        StoredJson.Rewrite(conn, tx, "\"template\"", CarryRecipes);
    });

    public override void Down() { }

    internal static void CarryRecipes(JsonSpan document, JsonEdits edits)
    {
        foreach (var holder in document.Objects())
        {
            if (holder.Member("unit") is not null) CarryKind(holder, edits);
            foreach (var thing in (holder.Member("things")?.Value.Items ?? []).Where(item => item.IsObject)) CarryKind(thing, edits);
            foreach (var grown in (holder.Member("styles")?.Value.Members ?? []).Select(style => style.Value).Concat(holder.Member("props")?.Value.Items ?? [])
                .Where(tree => tree.IsObject && WordOf(tree, "kind") == "tree" && WordOf(tree, "form") == "template"))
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

    private static void CarryKind(JsonSpan piece, JsonEdits edits)
    {
        if (WordOf(piece, "kind") == "schematic") edits.Restate(piece.Member("kind")!.Value, "object");
    }

    private static bool HoldsBlocks(JsonSpan style) =>
        WordOf(style, "kind") == "schematic" || WordOf(style, "kind") == "tree" && WordOf(style, "form") == "copied";

    private static string? WordOf(JsonSpan holder, string name) => holder.Member(name)?.Value.Text;

    private static readonly string[] Settings =
        ["form", "species", "wood", "stems", "leader", "flow", "branchAngle", "levels", "whorled", "leafSize", "body", "cut", "builder"];

    // A placement stating its blocks itself keeps where it stands and states the recipe in its place.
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

    // The parts of a copied tree in the order its rows first name them: its lowest course, the wood under its lowest leaf
    // or stacked on that course without a gap, and everything else.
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
