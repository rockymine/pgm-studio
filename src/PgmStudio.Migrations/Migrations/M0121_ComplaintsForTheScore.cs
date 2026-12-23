using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>A composed board states how many complaints it has, NULL until it is judged, and no score.</summary>
[Migration(121, "Complaints for the score")]
public sealed class M0121_ComplaintsForTheScore : Migration
{
    public override void Up()
    {
        Delete.Index("ix_composed_board_feed").OnTable("composed_board");
        Delete.Column("score").FromTable("composed_board");
        Alter.Table("composed_board").AddColumn("complaints").AsInt32().Nullable();
        FeedIndex("complaints");
    }

    public override void Down()
    {
        Delete.Index("ix_composed_board_feed").OnTable("composed_board");
        Delete.Column("complaints").FromTable("composed_board");
        Alter.Table("composed_board").AddColumn("score").AsDouble().NotNullable().WithDefaultValue(0);
        FeedIndex("score");
    }

    private void FeedIndex(string order) =>
        Create.Index("ix_composed_board_feed").OnTable("composed_board")
            .OnColumn("composer_version").Ascending()
            .OnColumn("band").Ascending()
            .OnColumn("symmetry").Ascending()
            .OnColumn(order).Ascending()
            .OnColumn("seed").Ascending();
}
