using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>A tree recipe may state the share of outer leaves left out; every stored row states nothing and keeps a full
/// crown.</summary>
[Migration(153, "A tree recipe states how thin its crown is")]
public sealed class M0153_TreeThin : Migration
{
    /// <inheritdoc/>
    public override void Up() => Alter.Table("tree_style").AddColumn("thin").AsDouble().Nullable();

    /// <inheritdoc/>
    public override void Down() => Delete.Column("thin").FromTable("tree_style");
}
