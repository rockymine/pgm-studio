using System.Globalization;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every stored anchor of a goal and every observer point that ends in a fraction names the block its piece stands on.</summary>
[Migration(125, "A goal's anchor names its block")]
public sealed class M0125_AnchorsNameTheirBlock : Migration
{
    private static readonly string[] Goals = ["destroyables", "cores", "controlPoints"];

    public override void Up() =>
        Execute.WithConnection((conn, tx) =>
        {
            foreach (var word in new[] { "\"anchor\"", "\"observer\"" }) StoredJson.Rewrite(conn, tx, word, CarryAnchors);
        });

    public override void Down() { }

    internal static void CarryAnchors(JsonSpan document, JsonEdits edits)
    {
        foreach (var holder in document.Objects())
        {
            if (M0115_PieceAreasAreRings.Named(holder, "observer") is { IsObject: true } observer) CarryPoint(M0115_PieceAreasAreRings.Named(observer, "point"), edits);
            foreach (var kind in Goals)
                if (M0115_PieceAreasAreRings.Named(holder, kind) is { IsArray: true } goals)
                    foreach (var goal in goals.Items.Where(goal => goal.IsObject))
                        CarryPoint(M0115_PieceAreasAreRings.Named(goal, "anchor"), edits);
        }
    }

    private static void CarryPoint(JsonSpan? point, JsonEdits edits)
    {
        if (point is not { IsObject: true } stated) return;
        foreach (var axis in new[] { "x", "z" }) Carry(M0115_PieceAreasAreRings.Named(stated, axis), edits);
    }

    private static void Carry(JsonSpan? stated, JsonEdits edits)
    {
        if (stated is not { Number: { } at } || double.IsInteger(at)) return;
        edits.Replace(stated, Math.Round(at, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture));
    }
}
