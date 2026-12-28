using System.Data;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Turns every stored theme into a list of paint rules; the way back restores empty tables.</summary>
[Migration(159, "Themes are paint rules")]
public sealed class M0159_ThemesAreRules : Migration
{
    private static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static readonly string[] Settings = ["bedrock_relative", "bedrock_value", "rim_edges", "wall_on_terrain_faces"];

    /// <inheritdoc/>
    public override void Up()
    {
        Alter.Table("theme").AddColumn("rules").AsCustom("JSON").Nullable();
        Execute.WithConnection(Carry);
        Alter.Column("rules").OnTable("theme").AsCustom("JSON").NotNullable();
        Delete.Table("theme_bucket");
        foreach (var column in Settings) Delete.Column(column).FromTable("theme");
    }

    /// <inheritdoc/>
    public override void Down()
    {
        Delete.FromTable("theme").AllRows();
        Delete.Column("rules").FromTable("theme");
        Alter.Table("theme").AddColumn("bedrock_relative").AsBoolean().NotNullable().WithDefaultValue(false)
            .AddColumn("bedrock_value").AsInt32().NotNullable().WithDefaultValue(1)
            .AddColumn("rim_edges").AsString(16).NotNullable().WithDefaultValue("drop")
            .AddColumn("wall_on_terrain_faces").AsBoolean().NotNullable().WithDefaultValue(true);
        Execute.Sql("""
            CREATE TABLE theme_bucket (
              id BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY, theme_id BIGINT NOT NULL, bucket VARCHAR(16) NOT NULL, style_id BIGINT NULL,
              block_id INT NULL, block_data INT NOT NULL DEFAULT 0, block_laid TINYINT(1) NOT NULL DEFAULT 0,
              depth INT NOT NULL DEFAULT 1, enabled TINYINT(1) NOT NULL DEFAULT 1, soil VARCHAR(1024) NULL,
              UNIQUE KEY ux_theme_bucket (theme_id, bucket),
              CONSTRAINT fk_theme_bucket_theme FOREIGN KEY (theme_id) REFERENCES theme (id) ON DELETE CASCADE,
              CONSTRAINT fk_theme_bucket_style FOREIGN KEY (style_id) REFERENCES style (id))
            """);
    }

    private static void Carry(IDbConnection conn, IDbTransaction tx)
    {
        var library = OldThemeLibrary.Read(conn, tx);
        StoredJson.RewriteWhole(conn, tx, "\"themes\"", new ThemeDocuments(library).Converted);
        foreach (var theme in library)
            StoredJson.Run(conn, tx, "UPDATE theme SET rules = @rules WHERE id = @id", ("@rules", ThemeRules.Of(theme.Theme)["paint"]!.ToJsonString(Plain)), ("@id", theme.Id));
    }
}
