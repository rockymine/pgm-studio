using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every kept document no change names goes, with no way back but a backup.</summary>
[Migration(150, "Old copies leave the database")]
public sealed class M0150_OldCopiesLeaveTheDatabase : Migration
{
    /// <inheritdoc/>
    public override void Up() => Execute.WithConnection(StoredJson.ForgetUnnamed);

    /// <inheritdoc/>
    public override void Down() { }
}
