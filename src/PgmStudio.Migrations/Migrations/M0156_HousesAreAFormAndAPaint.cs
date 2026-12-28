using System.Data;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every stored house style becomes a form and a paint, on maps and in the library; the way back holds the tables and no house.</summary>
[Migration(156, "Houses are a form and a paint")]
public sealed class M0156_HousesAreAFormAndAPaint : Migration
{
    private static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static readonly string[] Replaced =
        ["room_style_storey", "room_style_band", "room_style", "roof_style_band", "roof_style", "storey_style_band", "storey_style", "porch_style"];

    /// <inheritdoc/>
    public override void Up()
    {
        Library("house_style").WithColumn("footprint").AsString(16).NotNullable().WithColumn("form").AsCustom("JSON").NotNullable();
        Library("house_paint").WithColumn("rules").AsCustom("JSON").NotNullable();
        foreach (var table in new[] { "house_style", "house_paint" }) Execute.Sql($"ALTER TABLE {table} CONVERT TO CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci");
        Execute.WithConnection(Carry);
        foreach (var table in Replaced) Delete.Table(table);
    }

    /// <inheritdoc/>
    public override void Down()
    {
        foreach (var table in new[] { "house_style", "house_paint" }) Delete.Table(table);
        foreach (var table in OldHouseTables.Create.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) Execute.Sql(table);
    }

    private FluentMigrator.Builders.Create.Table.ICreateTableWithColumnSyntax Library(string table) => Create.Table(table)
        .WithColumn("id").AsInt64().PrimaryKey().Identity()
        .WithColumn("name").AsString(255).NotNullable()
        .WithColumn("seed_key").AsString(255).Nullable()
        .WithColumn("owner_uuid").AsString(36).Nullable()
        .WithColumn("created_at").AsDateTime().NotNullable();

    private static void Carry(IDbConnection conn, IDbTransaction tx)
    {
        var library = OldHouseLibrary.Read(conn, tx);
        StoredJson.RewriteWhole(conn, tx, "\"", new HouseDocuments(library).Converted);
        foreach (var house in library)
        {
            var (form, paint) = HouseSplit.Of(house.Style);
            StoredJson.Run(conn, tx, "INSERT INTO house_style (id, name, seed_key, owner_uuid, created_at, footprint, form) "
                + "SELECT id, name, seed_key, owner_uuid, created_at, footprint, @form FROM room_style WHERE id = @id", ("@form", form.ToJsonString(Plain)), ("@id", house.Id));
            StoredJson.Run(conn, tx, "INSERT INTO house_paint (id, name, seed_key, owner_uuid, created_at, rules) "
                + "SELECT id, name, seed_key, owner_uuid, created_at, @rules FROM room_style WHERE id = @id", ("@rules", paint.ToJsonString(Plain)), ("@id", house.Id));
        }
    }
}
