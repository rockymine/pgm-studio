using System.Text.Json;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>The shapes a stored modifier leaves alone become <c>blocks</c> masks with <c>not</c>; the way back
/// turns such a mask into the list again.</summary>
[Migration(140, "Modifiers leave shapes by a mask")]
public sealed class M0140_ModifiersLeaveShapesByMask : Migration
{
    public override void Up() => Execute.WithConnection((conn, tx) => StoredJson.Rewrite(conn, tx, "\"leaves\"", Mask));

    public override void Down() => Execute.WithConnection((conn, tx) => StoredJson.Rewrite(conn, tx, "\"masks\"", List));

    internal static void Mask(JsonSpan root, JsonEdits edits)
    {
        var drawn = root.Member("layers") is null ? null : root.Objects().SelectMany(holder => holder.Member("shapes")?.Value.Items ?? [])
            .Select(shape => shape.Member("id")?.Value.Text).OfType<string>().ToHashSet(StringComparer.Ordinal);
        foreach (var modifier in Modifiers(root))
        {
            if (modifier.Member("mask")?.Value is not { IsObject: true } area || area.Member("leaves") is not { } leaves) continue;
            var named = leaves.Value.Items.Select(item => item.Text).OfType<string>()
                .Where(id => drawn?.Contains(id) != false).ToList();
            edits.Remove(area, leaves);
            if (named.Count > 0)
                edits.Insert(modifier.End - 1, $",\"masks\":[{string.Join(",", named.Select(id => $"{{\"kind\":\"blocks\",\"of\":{JsonSerializer.Serialize(id)},\"not\":true}}"))}]");
        }
    }

    internal static void List(JsonSpan root, JsonEdits edits)
    {
        foreach (var modifier in Modifiers(root))
        {
            if (modifier.Member("masks")?.Value is not { IsArray: true } masks || modifier.Member("mask")?.Value is not { IsObject: true } area) continue;
            var named = masks.Items.Where(mask => mask.Member("parts") is null && mask.Member("not") is not null)
                .Select(mask => mask.Member("of")?.Value.Text).OfType<string>().ToList();
            edits.Remove(modifier, ["masks"]);
            if (named.Count > 0) edits.Insert(area.End - 1, $",\"leaves\":{JsonSerializer.Serialize(named)}");
        }
    }

    private static IEnumerable<JsonSpan> Modifiers(JsonSpan root) =>
        root.Objects().SelectMany(holder => holder.Member("modifiers")?.Value.Items ?? []).Where(entry => entry.IsObject && entry.Member("op") is not null);
}
