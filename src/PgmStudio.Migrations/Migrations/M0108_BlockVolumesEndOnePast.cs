using System.Text.Json;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>
/// A block volume states its far corner one past its last block, as a PGM cuboid does. Every stored volume moves
/// its three maxima up by one: an objective's <c>box</c>, a control point's <c>padBox</c>, <c>captureBox</c> and
/// <c>markerBox</c>, a flag's <c>net</c> and <c>bannerBox</c>, in every stored document (<see cref="StoredJson"/>),
/// and the maxima of the core and destroyable candidates a scan stored. Forward-only.
/// </summary>
[Migration(108, "Block volumes end one past their last block")]
public sealed class M0108_BlockVolumesEndOnePast : Migration
{
    private static readonly string[] Holders = ["box", "padBox", "captureBox", "markerBox", "net", "bannerBox"];
    private static readonly string[] Maxima = ["maxX", "maxY", "maxZ"];

    public override void Up()
    {
        Execute.WithConnection((conn, tx) => StoredJson.Rewrite(conn, tx, "\"maxX\"", CarryVolumes));
        foreach (var table in new[] { "core_candidate", "destroyable_candidate" })
            Execute.Sql($"UPDATE {table} SET max_x = max_x + 1, max_y = max_y + 1, max_z = max_z + 1");
    }

    public override void Down() { }

    internal static void CarryVolumes(JsonSpan document, JsonEdits edits)
    {
        foreach (var holder in document.Objects())
            foreach (var member in holder.Members.Where(member => Holders.Contains(member.Name)))
            {
                if (!IsVolume(member.Value)) continue;
                foreach (var name in Maxima)
                {
                    var value = member.Value.Member(name)!.Value;
                    edits.Replace(value, (value.Integer!.Value + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
                }
            }
    }

    // A volume is an object stating all six bounds as whole numbers; anything else under these names is left.
    private static bool IsVolume(JsonSpan value) =>
        value.IsObject
        && new[] { "minX", "minY", "minZ", "maxX", "maxY", "maxZ" }
            .All(name => value.Member(name) is { Value: { Type: JsonTokenType.Number, Integer: not null } });
}
