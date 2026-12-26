using System.Text;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every stored list of paint rules is turned round, for rules of which the last lies on top.</summary>
[Migration(133, "Later paint rules lie on top")]
public sealed class M0133_LaterPaintRulesLieOnTop : Migration
{
    public override void Up() => Turn();

    public override void Down() => Turn();

    private void Turn() => Execute.WithConnection((conn, tx) => StoredJson.RewriteWhole(conn, tx, "\"paint\"", TurnRound));

    internal static byte[]? TurnRound(byte[] document) => StoredJson.Carry(document, (root, edits) =>
    {
        if (root.Member("paint")?.Value is not { IsArray: true, Items: { Count: > 1 } rules } || !rules.All(rule => rule.IsObject)) return;
        foreach (var (rule, other) in rules.Zip(Enumerable.Reverse(rules)).Where(pair => pair.First != pair.Second))
        {
            edits.Cut(rule.Start, rule.End);
            edits.Insert(rule.End, Encoding.UTF8.GetString(document, other.Start, other.End - other.Start));
        }
    });
}
