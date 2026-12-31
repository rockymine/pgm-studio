using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>The table of the library's kits, one JSON document a row.</summary>
[Migration(172, "Library kits")]
public sealed class M0172_LibraryKits : Migration
{
    public override void Up()
    {
        Create.Table("library_kit")
            .WithColumn("id").AsInt64().PrimaryKey().Identity()
            .WithColumn("name").AsString(255).NotNullable()
            .WithColumn("seed_key").AsString(255).Nullable()
            .WithColumn("owner_uuid").AsString(36).Nullable()
            .WithColumn("kit").AsCustom("JSON").NotNullable()
            .WithColumn("created_at").AsDateTime().NotNullable();
        Execute.Sql("ALTER TABLE library_kit CONVERT TO CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci");
    }

    public override void Down() => Delete.Table("library_kit");
}
