using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every composed board is judged again at the next fill, so that its complaints name criteria in words.</summary>
[Migration(122, "Complaints are counted again")]
public sealed class M0122_ComplaintsAreCountedAgain : Migration
{
    public override void Up() => Execute.Sql("UPDATE composed_board SET complaints = NULL;");

    public override void Down() => Execute.Sql("UPDATE composed_board SET complaints = NULL;");
}
