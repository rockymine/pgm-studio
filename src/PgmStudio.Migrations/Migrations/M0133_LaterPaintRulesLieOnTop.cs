using System.Text;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every stored list of paint rules is turned round, and a rule by slope or noise states the patch floor it had.</summary>
[Migration(133, "Later paint rules lie on top")]
public sealed class M0133_LaterPaintRulesLieOnTop : Migration
{
    private const string Floor = ",\"patchFloor\":12}";

    public override void Up() => Turn(floors: true);

    public override void Down() => Turn(floors: false);

    private void Turn(bool floors) => Execute.WithConnection((conn, tx) => StoredJson.RewriteWhole(conn, tx, "\"paint\"", document => TurnRound(document, floors)));

    internal static byte[]? TurnRound(byte[] document, bool floors) => StoredJson.Carry(document, (root, edits) =>
    {
        if (root.Member("paint")?.Value is not { IsArray: true, Items: { Count: > 0 } rules } || !rules.All(rule => rule.IsObject)) return;
        foreach (var (rule, other) in rules.Zip(Enumerable.Reverse(rules)))
        {
            var (was, stated) = (Text(rule), Text(other));
            if (floors && (other.Member("slope") ?? other.Member("noise")) is not null && other.Member("near") is null) stated = stated[..^1] + Floor;
            else if (!floors && stated.EndsWith(Floor, StringComparison.Ordinal)) stated = stated[..^Floor.Length] + "}";
            if (stated == was) continue;
            edits.Cut(rule.Start, rule.End);
            edits.Insert(rule.End, stated);
        }

        string Text(JsonSpan rule) => Encoding.UTF8.GetString(document, rule.Start, rule.End - rule.Start);
    });
}
