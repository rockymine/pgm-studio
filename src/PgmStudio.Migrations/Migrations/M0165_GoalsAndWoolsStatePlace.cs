using System.Data;
using System.Globalization;
using FluentMigrator;
using PgmStudio.Geom;
using PgmStudio.Intent;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Carries stored goals, wool spawns and monuments to <c>x</c>, <c>z</c> and <c>height</c>, and spawn iron to iron cubes.</summary>
[Migration(165, "Goals, wools and monuments state their place")]
public sealed class M0165_GoalsAndWoolsStatePlace : Migration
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

    /// <summary>Carries one stored document; a sketched map drops the courses a laid room decides.</summary>
    internal static void Carried(JsonSpan root, JsonEdits edits, bool sketched)
    {
        if (!root.IsObject) return;
        foreach (var goal in Items(root, "destroyables").Concat(Items(root, "cores")).Concat(Items(root, "controlPoints")))
            Placed(goal, "anchor", height: null, edits);

        foreach (var wool in Items(root, "wools"))
        {
            var room = sketched && HasRoom(wool);
            if (wool.Member("spawn")?.Value is { IsObject: true } spawn && spawn.Member("y") is { } y)
                Placed(wool, "spawn", room ? null : At(y.Value.Number ?? 0), edits, wrapped: true);
            foreach (var monument in Items(wool, "monuments"))
                Monument(monument, room, edits);
        }

        var fold = StoredSymmetry.OfIntent(root, Fold.None);
        foreach (var spawn in Items(root, "spawns"))
        {
            var image = StoredSymmetry.Stamp(spawn)?.Image ?? 0;
            foreach (var iron in Items(spawn, "iron").Where(iron => iron.Member("x") is not null))
            {
                edits.Insert(iron.Start, Cube(iron, fold, image));
                edits.Cut(iron.Start, iron.End);
            }
        }
    }

    // The cube a stored marker stood for: a copy's is the image of the one the drawn side's marker stands for.
    private static string Cube(JsonSpan iron, Fold fold, int image)
    {
        var (x, z) = (Number(iron, "x"), Number(iron, "z"));
        ColumnRect cube;
        if (image == 0 || fold.Mode == FoldMode.None)
        {
            var (atX, atZ) = Column.OnHalves(x, z);
            cube = RoomFrames.IronCube(atX, atZ);
        }
        else
        {
            var (backX, backZ) = fold.ImageTurn(image).Inverse().About(x, z, fold.CentreX, fold.CentreZ);
            var (atX, atZ) = Column.OnHalves(backX, backZ);
            cube = fold.Image(RoomFrames.IronCube(atX, atZ), image);
        }
        return FormattableString.Invariant($"{{\"minX\":{cube.MinX},\"minZ\":{cube.MinZ},\"renew\":true}}");
    }

    private static void Monument(JsonSpan monument, bool room, JsonEdits edits)
    {
        if (monument.Member("location") is not { Value.IsObject: true } location) return;
        var point = location.Value;
        if (Number(point, "x") == 0 && Number(point, "y") == 0 && Number(point, "z") == 0)
        {
            edits.Remove(monument, location);
            return;
        }
        Placed(monument, "location", room ? null : At(Number(point, "y")), edits);
    }

    // States the x and z of a stored point on its holder, or on itself where it stays an object of its own.
    private static void Placed(JsonSpan holder, string member, string? height, JsonEdits edits, bool wrapped = false)
    {
        if (holder.Member(member) is not { Value.IsObject: true } point) return;
        var stated = height is null ? "" : $",\"height\":{height}";
        var members = FormattableString.Invariant(
            $"\"x\":{Number(point.Value, "x").ToString("R", CultureInfo.InvariantCulture)},\"z\":{Number(point.Value, "z").ToString("R", CultureInfo.InvariantCulture)}{stated}");
        if (wrapped)
        {
            edits.Insert(point.Value.Start, $"{{{members}}}");
            edits.Cut(point.Value.Start, point.Value.End);
            return;
        }
        edits.Insert(point.Start, members);
        edits.Cut(point.Start, point.Value.End);
    }

    private static bool HasRoom(JsonSpan wool) =>
        wool.Member("protection")?.Value is { IsArray: true, Items.Count: > 0 }
        || wool.Member("house")?.Value.Member("wings")?.Value is { IsArray: true, Items.Count: > 0 };

    private static double Number(JsonSpan holder, string name) => holder.Member(name)?.Value.Number ?? 0;

    private static string At(double course) => FormattableString.Invariant($"{{\"at\":{(int)Math.Floor(course)}}}");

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
