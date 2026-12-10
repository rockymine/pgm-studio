using System.Text.Json;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>
/// Every boulder form is built from the one boulder brush, so the form <c>arceon</c>, which was that brush at its
/// own lumps, is the form <c>round</c>; and a Tunnel's brush <c>arceon</c> is the brush <c>boulder</c>. Both are
/// carried in every stored document (<see cref="StoredJson"/>) at any depth, and the library's
/// <c>boulder_style.form</c> column with them. Forward-only.
/// </summary>
[Migration(104, "The arceon boulder form is round, and the arceon carve brush is boulder")]
public sealed class M0104_OneBoulderBrush : Migration
{
    public override void Up()
    {
        Execute.WithConnection((conn, tx) => StoredJson.Rewrite(conn, tx, "\"arceon\"", CarryBrush));
        Execute.Sql("UPDATE boulder_style SET form = 'round' WHERE form = 'arceon'");
    }

    public override void Down() { }

    internal static void CarryBrush(JsonSpan document, JsonEdits edits)
    {
        foreach (var holder in document.Objects())
        {
            if (holder.Member("form") is { Value: { Type: JsonTokenType.String, Text: "arceon" } form })
                edits.Restate(form, "round");
            if (holder.Member("brush") is { Value: { Type: JsonTokenType.String, Text: "arceon" } brush })
                edits.Restate(brush, "boulder");
        }
    }
}
