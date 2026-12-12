using System.Text.Json;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>
/// A monument is a size and a material, and its styles are presets with no plus-section column among them. Every
/// stored destroyable stating the style <c>column-plus</c> states <c>block</c> instead, with the size the column
/// stood in, 3 by 3 by 3, where it states no size of its own. Carried in every stored document
/// (<see cref="StoredJson"/>): a map intent's <c>destroyables</c> and a board's <c>placements.destroyables</c>
/// alike. Forward-only.
/// </summary>
[Migration(107, "A plus-section column monument is a block of its size")]
public sealed class M0107_ColumnPlusIsABlock : Migration
{
    private const string ColumnPlus = "column-plus";

    public override void Up() =>
        Execute.WithConnection((conn, tx) => StoredJson.Rewrite(conn, tx, ColumnPlus, CarryColumn));

    public override void Down() { }

    internal static void CarryColumn(JsonSpan document, JsonEdits edits)
    {
        foreach (var holder in document.Objects())
        {
            if (holder.Member("destroyables") is not { Value.IsArray: true } goals) continue;
            foreach (var goal in goals.Value.Items.Where(item => item.IsObject))
            {
                if (goal.Member("style") is not { Value: { Type: JsonTokenType.String } style }
                    || !string.Equals(style.Text, ColumnPlus, StringComparison.OrdinalIgnoreCase)) continue;
                edits.Restate(style, "block");
                if (goal.Member("size") is null)
                    edits.Insert(goal.Start + 1, SizeMember + ",");
            }
        }
    }

    // The column's own box: 3 by 3 in plan, and 3 tall, the one height a stored column ever had.
    private const string SizeMember = "\"size\":{\"width\":3,\"height\":3,\"depth\":3}";
}
