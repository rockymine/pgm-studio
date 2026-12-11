using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>
/// A boulder recipe states its width and its height against its form's own. Every stored row takes 1 for both,
/// which is the form's own shape.
/// </summary>
[Migration(106, "A boulder recipe states its width and height")]
public sealed class M0106_BoulderWidthAndHeight : Migration
{
    public override void Up()
    {
        Alter.Table("boulder_style").AddColumn("width").AsDouble().NotNullable().WithDefaultValue(1);
        Alter.Table("boulder_style").AddColumn("height").AsDouble().NotNullable().WithDefaultValue(1);
    }

    public override void Down()
    {
        Delete.Column("width").FromTable("boulder_style");
        Delete.Column("height").FromTable("boulder_style");
    }
}
