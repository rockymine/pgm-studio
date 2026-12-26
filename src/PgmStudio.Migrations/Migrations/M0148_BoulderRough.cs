using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>A boulder recipe may state how rough it is; every stored row states nothing and keeps the edge of its form.</summary>
[Migration(148, "A boulder recipe states how rough it is")]
public sealed class M0148_BoulderRough : Migration
{
    /// <inheritdoc/>
    public override void Up() => Alter.Table("boulder_style").AddColumn("rough").AsDouble().Nullable();

    /// <inheritdoc/>
    public override void Down() => Delete.Column("rough").FromTable("boulder_style");
}
