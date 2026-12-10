using System.Text.Json;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>
/// A layer names the thing it draws a slice of in place of stating <c>kind: made</c> and <c>part_of</c>. Every
/// stored layer stating <c>kind: made</c> names the thing its <c>part_of</c> named, or itself where it named
/// none, and the document holding it states each of those things once under <c>things</c> as a schematic. Every
/// other layer loses its <c>kind</c> and its <c>part_of</c>, which nothing read for ground. Carried in every stored
/// document (<see cref="StoredJson"/>), a refinement's <c>addLayers</c> as much as a layout's <c>layers</c>.
/// Forward-only.
/// </summary>
[Migration(105, "A layer names the thing it draws in place of kind made and part_of")]
public sealed class M0105_LayersNameTheirThing : Migration
{
    private static readonly string[] Stacks = ["layers", "addLayers"];

    public override void Up() =>
        Execute.WithConnection((conn, tx) => StoredJson.Rewrite(conn, tx, "ayers\"", CarryThing));

    public override void Down() { }

    internal static void CarryThing(JsonSpan document, JsonEdits edits)
    {
        foreach (var holder in document.Objects().ToList())
        {
            var things = new List<string>();
            foreach (var stack in Stacks)
            {
                if (holder.Member(stack) is not { Value.IsArray: true } layers) continue;
                foreach (var layer in layers.Value.Items.Where(item => item.IsObject))
                    if (Carry(layer, edits) is { } thing && !things.Contains(thing, StringComparer.Ordinal))
                        things.Add(thing);
            }
            if (things.Count == 0 || holder.Member("things") is not null) continue;
            var stated = string.Join(",", things.Select(thing =>
                $"{{\"id\":{JsonSerializer.Serialize(thing)},\"kind\":\"schematic\"}}"));
            edits.Insert(holder.Start + 1, $"\"things\":[{stated}],");
        }
    }

    // The thing one layer names once migrated, or null where it names none: a layer stating `kind: made` names
    // the thing its `part_of` states, or its own id, and any other layer has `kind` and `part_of` taken out.
    private static string? Carry(JsonSpan layer, JsonEdits edits)
    {
        var kind = layer.Member("kind");
        var partOf = layer.Member("part_of");
        if (kind is null && partOf is null) return null;

        var made = kind?.Value is { Type: JsonTokenType.String, Text: var word }
                   && string.Equals(word, "made", StringComparison.OrdinalIgnoreCase);
        if (!made)
        {
            RemoveBoth(layer, kind, partOf, edits);
            return null;
        }

        if (partOf?.Value is { Type: JsonTokenType.String, Text: { Length: > 0 } named })
        {
            edits.Remove(layer, kind!);
            edits.Rename(partOf, "thing");
            return named;
        }
        if (layer.Member("id")?.Value is not { Type: JsonTokenType.String, Text: { Length: > 0 } id })
        {
            RemoveBoth(layer, kind, partOf, edits);
            return null;
        }
        edits.Rename(kind!, "thing");
        edits.Restate(kind!.Value, id);
        if (partOf is not null) edits.Remove(layer, partOf);
        return id;
    }

    // Takes out a layer's `kind` and `part_of`, as one cut where they stand side by side at its end so the two
    // cuts do not overlap.
    private static void RemoveBoth(JsonSpan layer, JsonMember? kind, JsonMember? partOf, JsonEdits edits)
    {
        var members = layer.Members;
        var lastTwo = kind is not null && partOf is not null
                      && members.IndexOf(kind) >= members.Count - 2 && members.IndexOf(partOf) >= members.Count - 2;
        if (lastTwo && members.Count > 2)
        {
            edits.Cut(members[^3].Value, members[^1].Value);
            return;
        }
        if (lastTwo && members.Count == 2)
        {
            edits.Cut(layer.Start + 1, layer.End - 1);
            return;
        }
        if (kind is not null) edits.Remove(layer, kind);
        if (partOf is not null) edits.Remove(layer, partOf);
    }
}
