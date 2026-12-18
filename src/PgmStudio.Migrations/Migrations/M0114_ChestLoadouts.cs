using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>The library's chest loadouts: a name, the seed folder entry it holds, its maker and its stacks as JSON.</summary>
[Migration(114, "Chest loadouts")]
public sealed class M0114_ChestLoadouts : Migration
{
    public override void Up()
    {
        Create.Table("chest_loadout")
            .WithColumn("id").AsInt64().PrimaryKey().Identity()
            .WithColumn("name").AsString(255).NotNullable()
            .WithColumn("seed_key").AsString(255).Nullable()
            .WithColumn("owner_uuid").AsString(36).Nullable()
            .WithColumn("items").AsCustom("JSON").NotNullable()
            .WithColumn("created_at").AsDateTime().NotNullable();
        Execute.Sql("ALTER TABLE chest_loadout CONVERT TO CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci");
    }

    public override void Down() => Delete.Table("chest_loadout");
}
