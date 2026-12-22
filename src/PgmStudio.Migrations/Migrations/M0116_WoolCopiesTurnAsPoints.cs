using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentMigrator;
using PgmStudio.Geom;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every stored copy of a wool that stands where its wool turned as a block moves to where it turns as a point.</summary>
[Migration(116, "A wool's copies turn as points")]
public sealed class M0116_WoolCopiesTurnAsPoints : Migration
{
    private const string UnstatedMode = "rot_180";

    public override void Up() => Execute.WithConnection((conn, tx) =>
    {
        var boards = new Dictionary<string, Fold>(StringComparer.Ordinal);
        using (var select = conn.CreateCommand())
        {
            select.Transaction = tx;
            select.CommandText = "SELECT m.slug, a.data FROM map_artifact a JOIN map m ON m.id = a.map_id WHERE a.kind = 'sketch_layout_json'";
            using var reader = select.ExecuteReader();
            while (reader.Read()) boards[reader.GetString(0)] = SymmetryOf(Encoding.UTF8.GetString((byte[])reader.GetValue(1)));
        }
        StoredJson.RewriteMaps(conn, tx, "\"wools\"",
            slug => (document, edits) => CarrySpawns(document, edits, boards.GetValueOrDefault(slug, Fold.None)));
    });

    public override void Down() { }

    internal static Fold SymmetryOf(string layout)
    {
        try
        {
            var setup = JsonNode.Parse(layout)?["setup"];
            return new Fold(setup?["mirror_mode"]?.GetValue<string>() ?? UnstatedMode,
                setup?["center"]?["cx"]?.GetValue<double>() ?? 0, setup?["center"]?["cz"]?.GetValue<double>() ?? 0);
        }
        catch (JsonException) { return Fold.None; }
    }

    internal static void CarrySpawns(JsonSpan intent, JsonEdits edits, Fold board)
    {
        if (intent.Member("wools")?.Value is not { IsArray: true } wools) return;
        if (Stated(intent) is { } stated) board = stated;

        var units = wools.Items.Select(wool => (Stamp: Stamp(wool), Spawn: wool.Member("spawn")?.Value))
            .Where(wool => wool.Stamp is not null && wool.Spawn is not null)
            .GroupBy(wool => wool.Stamp!.Value.Unit, StringComparer.Ordinal);
        foreach (var unit in units)
        {
            if (unit.FirstOrDefault(wool => wool.Stamp!.Value.Image == 0).Spawn is not { } authored || Block(authored) is not { } at) continue;
            foreach (var (stamp, spawn) in unit)
            {
                if (stamp!.Value.Image is not (> 0 and var image) || image >= board.Order || Block(spawn!) is not { } stands) continue;
                var (middleX, middleZ) = board.Point(at.X + 0.5, at.Z + 0.5, image);
                var (x, z) = board.Point(at.X, at.Z, image);
                if ((middleX - 0.5, middleZ - 0.5) != (stands.X, stands.Z) || (x, z) == (stands.X, stands.Z)) continue;
                edits.Replace(spawn!.Member("x")!.Value, JsonSerializer.Serialize(x + 0.0));
                edits.Replace(spawn.Member("z")!.Value, JsonSerializer.Serialize(z + 0.0));
            }
        }
    }

    private static Fold? Stated(JsonSpan intent)
    {
        if (intent.Member("symmetry")?.Value is not { IsObject: true } symmetry) return null;
        return symmetry.Member("mode")?.Value.Text is { } mode
            ? new Fold(mode, symmetry.Member("centerX")?.Value.Number ?? 0, symmetry.Member("centerZ")?.Value.Number ?? 0)
            : null;
    }

    private static (string Unit, int Image)? Stamp(JsonSpan wool) =>
        wool.Member("stamp")?.Value is { IsObject: true } stamp && stamp.Member("unit")?.Value.Text is { } unit
            ? (unit, (int)(stamp.Member("image")?.Value.Integer ?? 0))
            : null;

    private static (long X, long Z)? Block(JsonSpan spawn) =>
        spawn.Member("x")?.Value.Integer is { } x && spawn.Member("z")?.Value.Integer is { } z ? (x, z) : null;
}
