using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every stored boulder loses its moss: the column of the library and the field of the documents.</summary>
[Migration(120, "Boulders carry no moss")]
public sealed class M0120_BouldersCarryNoMoss : Migration
{
    public override void Up()
    {
        Delete.Column("mossy").FromTable("boulder_style");
        Execute.WithConnection((conn, tx) => StoredJson.Rewrite(conn, tx, "\"mossy\"", TakeMoss));
    }

    public override void Down() => Alter.Table("boulder_style").AddColumn("mossy").AsBoolean().NotNullable().WithDefaultValue(true);

    internal static void TakeMoss(JsonSpan document, JsonEdits edits)
    {
        foreach (var boulder in document.Objects().Where(value => value.Member("kind")?.Value.Text == "boulder"))
            if (boulder.Member("mossy") is { } moss) edits.Remove(boulder, moss);
    }
}
