using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Removes an admin's level for rule <c>WL2</c>, "wool off spawn", which no criterion cites.</summary>
[Migration(130, "No level for the rule wool off spawn")]
public sealed class M0130_WoolOffSpawnLeaves : Migration
{
    public override void Up() => Delete.FromTable("rule_level").Row(new { rule = "WL2" });

    public override void Down() { }
}
