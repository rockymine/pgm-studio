using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>A stored spawn says whether it spreads its players and whether it picks only safe places.</summary>
[Migration(152, "Spawns spread and safe")]
public sealed class M0152_SpawnsSpreadAndSafe : Migration
{
    /// <inheritdoc/>
    public override void Up()
    {
        Alter.Table("spawn").AddColumn("spread").AsBoolean().NotNullable().WithDefaultValue(false);
        Alter.Table("spawn").AddColumn("safe").AsBoolean().NotNullable().WithDefaultValue(false);
    }

    /// <inheritdoc/>
    public override void Down()
    {
        Delete.Column("spread").FromTable("spawn");
        Delete.Column("safe").FromTable("spawn");
    }
}
