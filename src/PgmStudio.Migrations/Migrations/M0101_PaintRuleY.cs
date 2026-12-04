using System.Text.Json;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>
/// A paint rule states the y its top course must stand at as <c>y</c>, where it stated <c>height</c>. Every rule
/// of every stored <c>paint</c> list is carried, in any stored document (<see cref="StoredJson"/>): the key is
/// renamed and its pair kept. A rule is an entry of a <c>paint</c> list stating a <c>material</c>, and its
/// <c>height</c> is a pair; no other <c>height</c> is touched. Forward-only.
/// </summary>
[Migration(101, "A paint rule's height is a y")]
public sealed class M0101_PaintRuleY : Migration
{
    public override void Up() =>
        Execute.WithConnection((conn, tx) => StoredJson.Rewrite(conn, tx, "\"paint\"", Carry));

    public override void Down() { }

    internal static void Carry(JsonSpan document, JsonEdits edits)
    {
        foreach (var holder in document.Objects())
        {
            if (holder.Member("paint")?.Value is not { IsArray: true } rules) continue;
            foreach (var rule in rules.Items)
                if (rule.IsObject && rule.Member("material") is not null && rule.Member("y") is null
                    && rule.Member("height") is { Value.Type: JsonTokenType.StartArray } height)
                    edits.Rename(height, "y");
        }
    }
}
