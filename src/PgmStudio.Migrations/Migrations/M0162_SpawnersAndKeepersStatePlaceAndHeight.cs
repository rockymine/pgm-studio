using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Carries a stored spawner and keeper to <c>x</c>, <c>z</c>, <c>height</c> and <c>turn</c>.</summary>
[Migration(162, "Spawners and keepers state place and height")]
public sealed class M0162_SpawnersAndKeepersStatePlaceAndHeight : Migration
{
    /// <inheritdoc/>
    public override void Up() => Execute.WithConnection((conn, tx) =>
        StoredJson.Rewrite(conn, tx, "\"", Carried));

    /// <inheritdoc/>
    public override void Down() { }

    /// <summary>Carries one stored document, leaving one without the old fields as it is.</summary>
    internal static void Carried(JsonSpan root, JsonEdits edits)
    {
        if (!root.IsObject) return;
        foreach (var spawner in Items(root, "spawners"))
            if (spawner.Member("at") is { Value.IsObject: true } at) Placed(at, edits);

        foreach (var shop in Items(root, "shops"))
        {
            if (shop.Member("keeper")?.Value is not { IsObject: true } keeper) continue;
            if (keeper.Member("at") is { Value.IsObject: true } at) Placed(at, edits);
            else if (keeper.Member("at") is { Value.Type: System.Text.Json.JsonTokenType.Null } none) edits.Remove(keeper, none);
            if (keeper.Member("yaw") is { } yaw) edits.Rename(yaw, "turn");
        }
    }

    private static void Placed(JsonMember at, JsonEdits edits)
    {
        var value = at.Value;
        var x = value.Member("x")?.Value.Number ?? 0;
        var y = value.Member("y")?.Value.Number ?? 0;
        var z = value.Member("z")?.Value.Number ?? 0;
        var course = (int)Math.Round(y, MidpointRounding.AwayFromZero);
        edits.Insert(at.Start, FormattableString.Invariant($"\"x\":{x:R},\"z\":{z:R},\"height\":{{\"at\":{course}}}"));
        edits.Cut(at.Start, value.End);
    }

    private static IEnumerable<JsonSpan> Items(JsonSpan holder, string name) =>
        holder.Member(name) is { Value.IsArray: true } list ? list.Value.Items.Where(item => item.IsObject) : [];
}
