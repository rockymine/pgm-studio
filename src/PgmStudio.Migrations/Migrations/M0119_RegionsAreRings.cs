using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every stored protection, build hole and zone restates its rectangles as rings of their four corners.</summary>
[Migration(119, "Protections, build holes and zones are rings of corners")]
public sealed class M0119_RegionsAreRings : Migration
{
    private static readonly (string Holder, string Region)[] Lists = [("spawns", "protection"), ("wools", "protection"), ("zones", "area")];

    public override void Up() =>
        Execute.WithConnection((conn, tx) => StoredJson.Rewrite(conn, tx, "\"minX\"", CarryRegions));

    public override void Down() { }

    internal static void CarryRegions(JsonSpan document, JsonEdits edits)
    {
        foreach (var holder in document.Objects())
        {
            foreach (var (name, region) in Lists)
                if (M0115_PieceAreasAreRings.Named(holder, name) is { IsArray: true } pieces)
                    foreach (var piece in pieces.Items.Where(piece => piece.IsObject)) Carry(piece, region, edits);
            if (M0115_PieceAreasAreRings.Named(holder, "build") is { IsObject: true } build) Carry(build, "holes", edits);
        }
    }

    private static void Carry(JsonSpan holder, string region, JsonEdits edits)
    {
        if (M0115_PieceAreasAreRings.Named(holder, region) is not { IsArray: true } rings) return;
        foreach (var ring in rings.Items) M0115_PieceAreasAreRings.Carry(ring, edits);
    }
}
