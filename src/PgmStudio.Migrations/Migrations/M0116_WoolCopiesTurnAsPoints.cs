using System.Text.Json;
using FluentMigrator;
using PgmStudio.Geom;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every stored copy of a wool that stands where its wool turned as a block moves to where it turns as a point.</summary>
[Migration(116, "A wool's copies turn as points")]
public sealed class M0116_WoolCopiesTurnAsPoints : Migration
{
    public override void Up() => Execute.WithConnection((conn, tx) =>
    {
        var boards = StoredSymmetry.OfMaps(conn, tx);
        StoredJson.RewriteMaps(conn, tx, "\"wools\"",
            slug => (document, edits) => CarrySpawns(document, edits, boards.GetValueOrDefault(slug, Fold.None)));
    });

    public override void Down() { }

    internal static void CarrySpawns(JsonSpan intent, JsonEdits edits, Fold board)
    {
        if (intent.Member("wools")?.Value is not { IsArray: true } wools) return;
        board = StoredSymmetry.OfIntent(intent, board);

        var units = wools.Items.Select(wool => (Stamp: StoredSymmetry.Stamp(wool), Spawn: wool.Member("spawn")?.Value))
            .Where(wool => wool.Stamp is not null && wool.Spawn is not null)
            .GroupBy(wool => wool.Stamp!.Value.Unit, StringComparer.Ordinal);
        foreach (var unit in units)
        {
            if (unit.FirstOrDefault(wool => wool.Stamp!.Value.Image == 0).Spawn is not { } authored
                || StoredSymmetry.Block(authored) is not { } at) continue;
            foreach (var (stamp, spawn) in unit)
            {
                if (stamp!.Value.Image is not (> 0 and var image) || image >= board.Order
                    || StoredSymmetry.Block(spawn!) is not { } stands) continue;
                var (middleX, middleZ) = board.Point(at.X + 0.5, at.Z + 0.5, image);
                var (x, z) = board.Point(at.X, at.Z, image);
                if ((middleX - 0.5, middleZ - 0.5) != (stands.X, stands.Z) || (x, z) == (stands.X, stands.Z)) continue;
                edits.Replace(spawn!.Member("x")!.Value, JsonSerializer.Serialize(x + 0.0));
                edits.Replace(spawn.Member("z")!.Value, JsonSerializer.Serialize(z + 0.0));
            }
        }
    }
}
