using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every composed board drops its complaints and is judged again at the next fill, which stores them as findings.</summary>
[Migration(123, "Complaints are findings")]
public sealed class M0123_ComplaintsAreFindings : Migration
{
    private const string Dropped = "UPDATE composed_board SET complaints = NULL, card_json = JSON_REMOVE(card_json, '$.complaints');";

    public override void Up() => Execute.Sql(Dropped);

    public override void Down() => Execute.Sql(Dropped);
}
