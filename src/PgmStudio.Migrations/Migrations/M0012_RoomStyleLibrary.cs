using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>The room style library: a style's extents and door, and the material courses bound to each part.</summary>
[Migration(12, "The room-style library")]
public sealed class M0012_RoomStyleLibrary : Migration
{
    public override void Up()
    {
        Create.Table("room_style")
            .WithColumn("id").AsInt64().PrimaryKey().Identity()
            .WithColumn("name").AsString(255).NotNullable().WithDefaultValue("")
            .WithColumn("floor_depth").AsInt32().NotNullable().WithDefaultValue(1)
            .WithColumn("wall_height").AsInt32().NotNullable().WithDefaultValue(7)
            .WithColumn("roof_thickness").AsInt32().NotNullable().WithDefaultValue(1)
            .WithColumn("eave").AsString(16).NotNullable().WithDefaultValue("flush")     // flush | overlap
            .WithColumn("roof_hole").AsBoolean().NotNullable().WithDefaultValue(true)
            .WithColumn("door").AsString(32).NotNullable().WithDefaultValue("stained-glass-pane")
            .WithColumn("door_height").AsInt32().NotNullable().WithDefaultValue(3)
            .WithColumn("created_at").AsDateTime().NotNullable();
        Execute.Sql("ALTER TABLE `room_style` CONVERT TO CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci");

        Create.Table("room_style_course")
            .WithColumn("id").AsInt64().PrimaryKey().Identity()
            .WithColumn("room_style_id").AsInt64().NotNullable()
            .WithColumn("part").AsString(16).NotNullable()          // floor | wall | roof
            .WithColumn("ordinal").AsInt32().NotNullable()          // 0 = nearest the part's own base
            .WithColumn("style_id").AsInt64().NotNullable()
            .WithColumn("height").AsInt32().NotNullable().WithDefaultValue(1);

        // A room style's courses die with it; a style may not be deleted while a course binds it — the same
        // cascade/restrict pair theme_bucket uses, for the same reason.
        Create.ForeignKey("fk_room_course_style_owner").FromTable("room_style_course").ForeignColumn("room_style_id")
              .ToTable("room_style").PrimaryColumn("id").OnDelete(System.Data.Rule.Cascade);
        Create.ForeignKey("fk_room_course_style").FromTable("room_style_course").ForeignColumn("style_id")
              .ToTable("style").PrimaryColumn("id");

        Create.Index("ux_room_style_course").OnTable("room_style_course").OnColumn("room_style_id").Ascending()
              .OnColumn("part").Ascending().OnColumn("ordinal").Ascending().WithOptions().Unique();
        Create.Index("ix_room_style_course_style").OnTable("room_style_course").OnColumn("style_id").Ascending();
    }

    public override void Down()
    {
        Delete.Table("room_style_course");
        Delete.Table("room_style");
    }
}
