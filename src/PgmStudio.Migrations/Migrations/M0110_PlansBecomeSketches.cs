using System.Data;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentMigrator;
using PgmStudio.Migrations.Migrations.M0110;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Migrations.Migrations;

/// <summary>
/// A stored plan becomes the sketch it builds. Every <c>plan</c> row and every map's <c>plan_json</c> document is
/// compiled into a layout and an intent and kept in <c>sketch_archive</c>, with the name, origin, seed and composer
/// version it was stored under and, for a map's plan, the map's slug. Then the <c>plan</c> table, the maps'
/// <c>plan_json</c> documents and <c>map.plan_source_id</c> go. A plan that does not read or compile stops the
/// migration. Down restores the empty plan table and column and keeps no archived sketch.
/// <para>A plan is read and compiled by the plan reader and compiler in <c>M0110/</c>, which only this
/// migration uses.</para>
/// </summary>
[Migration(110, "Plans become sketches")]
public sealed class M0110_PlansBecomeSketches : Migration
{
    private const string Json = "JSON";

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public override void Up()
    {
        Create.Table("sketch_archive")
            .WithColumn("id").AsInt64().PrimaryKey().Identity()
            .WithColumn("name").AsString(255).NotNullable().WithDefaultValue("")
            .WithColumn("origin").AsString(16).NotNullable()
            .WithColumn("map_slug").AsString(255).Nullable()
            .WithColumn("seed").AsCustom("BIGINT UNSIGNED").Nullable()
            .WithColumn("composer_version").AsString(32).Nullable()
            .WithColumn("layout_json").AsCustom(Json).NotNullable()
            .WithColumn("intent_json").AsCustom(Json).NotNullable()
            .WithColumn("created_at").AsDateTime().NotNullable();
        Execute.Sql("ALTER TABLE `sketch_archive` CONVERT TO CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci");

        Execute.WithConnection(Archive);

        Execute.Sql("DELETE FROM map_artifact WHERE kind = 'plan_json'");
        Delete.Column("plan_source_id").FromTable("map");
        Delete.Table("plan");
    }

    public override void Down()
    {
        Create.Table("plan")
            .WithColumn("id").AsInt64().PrimaryKey().Identity()
            .WithColumn("name").AsString(255).NotNullable().WithDefaultValue("")
            .WithColumn("origin").AsString(16).NotNullable()
            .WithColumn("plan_json").AsCustom(Json).NotNullable()
            .WithColumn("content_hash").AsFixedLengthString(64).NotNullable()
            .WithColumn("parent_id").AsInt64().Nullable()
            .WithColumn("request_json").AsCustom(Json).Nullable()
            .WithColumn("seed").AsCustom("BIGINT UNSIGNED").Nullable()
            .WithColumn("composer_version").AsString(32).Nullable()
            .WithColumn("created_at").AsDateTime().NotNullable()
            .WithColumn("updated_at").AsDateTime().NotNullable()
            .WithColumn("structure").AsString(255).Nullable();
        Execute.Sql("ALTER TABLE `plan` CONVERT TO CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci");
        Create.ForeignKey("fk_plan_parent").FromTable("plan").ForeignColumn("parent_id")
              .ToTable("plan").PrimaryColumn("id").OnDelete(Rule.SetNull);
        Create.Index("ix_plan_origin").OnTable("plan").OnColumn("origin").Ascending();
        Create.Index("ix_plan_content_hash").OnTable("plan").OnColumn("content_hash").Ascending();
        Create.Index("ix_plan_parent").OnTable("plan").OnColumn("parent_id").Ascending();
        Create.Index("ix_plan_structure").OnTable("plan").OnColumn("structure").Ascending();
        Alter.Table("map").AddColumn("plan_source_id").AsInt64().Nullable();
        Delete.Table("sketch_archive");
    }

    private static void Archive(IDbConnection conn, IDbTransaction tx)
    {
        var plans = new List<(string Name, string Origin, string? Slug, object Seed, object Version, DateTime At, string Plan)>();
        using (var sel = Command(conn, tx, "SELECT name, origin, seed, composer_version, created_at, plan_json FROM `plan` ORDER BY id"))
        using (var reader = sel.ExecuteReader())
            while (reader.Read())
                plans.Add((reader.GetString(0), reader.GetString(1), null, reader.GetValue(2), reader.GetValue(3),
                    reader.GetDateTime(4), reader.GetString(5)));
        using (var sel = Command(conn, tx,
                   "SELECT m.name, m.slug, a.data FROM map_artifact a JOIN map m ON m.id = a.map_id WHERE a.kind = 'plan_json' ORDER BY a.id"))
        using (var reader = sel.ExecuteReader())
            while (reader.Read())
                plans.Add((reader.GetString(0), "map", reader.GetString(1), DBNull.Value, DBNull.Value, DateTime.UtcNow,
                    Encoding.UTF8.GetString((byte[])reader.GetValue(2))));

        foreach (var plan in plans)
        {
            var (layout, intent) = Compile(plan.Plan, plan.Slug ?? plan.Name);
            using var insert = Command(conn, tx,
                "INSERT INTO sketch_archive (name, origin, map_slug, seed, composer_version, layout_json, intent_json, created_at) "
                + "VALUES (@name, @origin, @slug, @seed, @version, @layout, @intent, @at)",
                ("@name", plan.Name), ("@origin", plan.Origin), ("@slug", (object?)plan.Slug ?? DBNull.Value),
                ("@seed", plan.Seed), ("@version", plan.Version), ("@layout", layout), ("@intent", intent), ("@at", plan.At));
            insert.ExecuteNonQuery();
        }
    }

    /// <summary>The layout and the intent a stored plan builds, as the documents a map keeps them in.</summary>
    internal static (string Layout, string Intent) Compile(string planJson, string name)
    {
        var plan = BoardModel.Parse(planJson)
            ?? throw new InvalidOperationException($"the stored plan '{name}' does not read as a plan");
        var (layout, intent) = BoardCompiler.Compile(plan);
        var drawn = JsonSerializer.SerializeToNode(layout, SketchLayout.Json)!;
        drawn["setup"]!["mirror_mode"] = plan.Globals.Symmetry;
        drawn["setup"]!["center"] = new JsonObject { ["cx"] = 0, ["cz"] = 0 };
        return (drawn.ToJsonString(SketchLayout.Json), JsonSerializer.Serialize(intent, Web));
    }

    private static IDbCommand Command(IDbConnection conn, IDbTransaction tx, string sql, params (string Name, object Value)[] values)
    {
        var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        foreach (var (name, value) in values)
        {
            var parameter = cmd.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = value;
            cmd.Parameters.Add(parameter);
        }
        return cmd;
    }
}
