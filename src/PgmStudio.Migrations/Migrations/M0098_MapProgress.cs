using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>
/// A map's <c>stage</c> column is its <c>progress</c>. The column is renamed in place, so every row keeps the
/// word it held — <c>sketch</c>, <c>configure</c> or <c>edit</c> — with its type and default.
/// </summary>
[Migration(98, "A map's stage is its progress")]
public sealed class M0098_MapProgress : Migration
{
    public override void Up() => Execute.Sql("ALTER TABLE map RENAME COLUMN stage TO progress");

    public override void Down() => Execute.Sql("ALTER TABLE map RENAME COLUMN progress TO stage");
}
