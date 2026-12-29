using System.Data;
using System.Globalization;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Carries stored spawns, starts, observers, sign holders and flag posts to <c>x</c>, <c>z</c>, <c>height</c> and <c>turn</c>.</summary>
[Migration(164, "Spawns, observers and flag posts state place and turn")]
public sealed class M0164_ArrivalsAndPostsStatePlace : Migration
{
    private const string Layers = "\"layers\"";

    /// <inheritdoc/>
    public override void Up() => Execute.WithConnection((conn, tx) =>
    {
        var sketched = Sketched(conn, tx);
        StoredJson.RewriteMaps(conn, tx, "\"", slug => (root, edits) => Carried(root, edits, sketched.Contains(slug)));
        StoredJson.RewriteComposed(conn, tx, "\"", layout => (root, edits) => Carried(root, edits, layout.Contains(Layers)));
    });

    /// <inheritdoc/>
    public override void Down() { }

    /// <summary>Carries one stored document; a sketched map drops spawn and post courses.</summary>
    internal static void Carried(JsonSpan root, JsonEdits edits, bool sketched)
    {
        if (!root.IsObject) return;
        foreach (var spawn in Items(root, "spawns").Concat(Items(root, "starts"))) Placed(spawn, "point", !sketched, edits);
        foreach (var flag in Items(root, "flags"))
            foreach (var post in Items(flag, "posts")) Placed(post, "at", !sketched, edits);

        if (root.Member("observer")?.Value is not { IsObject: true } observer) return;
        Placed(observer, "point", observer.Member("height")?.Value.IsObject != true, edits);
        foreach (var holder in Items(observer, "signHolders"))
        {
            Placed(holder, "point", true, edits);
            if (holder.Member("facing") is not { } facing) continue;
            edits.Rename(facing, "turn");
            edits.Replace(facing.Value, $"{Turn(facing.Value.Text)}");
        }
    }

    private static void Placed(JsonSpan holder, string member, bool course, JsonEdits edits)
    {
        if (holder.Member("yaw") is { } yaw) edits.Rename(yaw, "turn");
        if (holder.Member(member) is not { Value.IsObject: true } point) return;
        var x = point.Value.Member("x")?.Value.Number ?? 0;
        var y = point.Value.Member("y")?.Value.Number ?? 0;
        var z = point.Value.Member("z")?.Value.Number ?? 0;
        var height = course ? FormattableString.Invariant($",\"height\":{{\"at\":{(int)Math.Floor(y)}}}") : "";
        edits.Insert(point.Start, FormattableString.Invariant($"\"x\":{x.ToString("R", CultureInfo.InvariantCulture)},\"z\":{z.ToString("R", CultureInfo.InvariantCulture)}{height}"));
        edits.Cut(point.Start, point.Value.End);
    }

    private static int Turn(string? side) => side switch
    {
        "north" => 0,
        "east" => 90,
        "west" => 270,
        _ => 180,
    };

    private static HashSet<string> Sketched(IDbConnection conn, IDbTransaction tx)
    {
        using var command = StoredJson.Command(conn, tx,
            "SELECT m.slug FROM map m JOIN map_artifact a ON a.map_id = m.id WHERE a.kind = 'sketch_layout_json' AND INSTR(a.data, @layers) > 0",
            [("@layers", Layers)]);
        using var reader = command.ExecuteReader();
        HashSet<string> slugs = [];
        while (reader.Read()) slugs.Add(reader.GetString(0));
        return slugs;
    }

    private static IEnumerable<JsonSpan> Items(JsonSpan holder, string name) =>
        holder.Member(name) is { Value.IsArray: true } list ? list.Value.Items.Where(item => item.IsObject) : [];
}
