using System.Data;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using PgmStudio.Geom;

namespace PgmStudio.Migrations;

/// <summary>The symmetry a stored intent's copies were made under, for a rule that moves a copy.</summary>
internal static class StoredSymmetry
{
    private const string UnstatedMode = "rot_180";

    /// <summary>The symmetry every map's sketch states, by the map's slug.</summary>
    public static Dictionary<string, Fold> OfMaps(IDbConnection conn, IDbTransaction tx)
    {
        var boards = new Dictionary<string, Fold>(StringComparer.Ordinal);
        using var select = conn.CreateCommand();
        select.Transaction = tx;
        select.CommandText = "SELECT m.slug, a.data FROM map_artifact a JOIN map m ON m.id = a.map_id WHERE a.kind = 'sketch_layout_json'";
        using var reader = select.ExecuteReader();
        while (reader.Read()) boards[reader.GetString(0)] = OfLayout(Encoding.UTF8.GetString((byte[])reader.GetValue(1)));
        return boards;
    }

    /// <summary>The symmetry a stored sketch states; none for one that does not read.</summary>
    public static Fold OfLayout(string layout)
    {
        try
        {
            var setup = JsonNode.Parse(layout)?["setup"];
            return Of(setup?["mirror_mode"]?.GetValue<string>() ?? UnstatedMode,
                setup?["center"]?["cx"]?.GetValue<double>() ?? 0, setup?["center"]?["cz"]?.GetValue<double>() ?? 0);
        }
        catch (JsonException) { return Fold.None; }
    }

    /// <summary>The symmetry an intent states for itself, or <paramref name="board"/> where it states none.</summary>
    public static Fold OfIntent(JsonSpan intent, Fold board) =>
        intent.Member("symmetry")?.Value is { IsObject: true } symmetry && symmetry.Member("mode")?.Value.Text is { } mode
            ? Of(mode, symmetry.Member("centerX")?.Value.Number ?? 0, symmetry.Member("centerZ")?.Value.Number ?? 0)
            : board;

    private static Fold Of(string mode, double centreX, double centreZ) => new(FoldModes.OfWord(mode) ?? FoldMode.None, centreX, centreZ);

    /// <summary>The unit and the image a stored piece's stamp names, or null where it has none.</summary>
    public static (string Unit, int Image)? Stamp(JsonSpan piece) =>
        piece.Member("stamp")?.Value is { IsObject: true } stamp && stamp.Member("unit")?.Value.Text is { } unit
            ? (unit, (int)(stamp.Member("image")?.Value.Integer ?? 0))
            : null;

    /// <summary>The whole <c>x</c> and <c>z</c> a stored piece states, or null where either is no whole number.</summary>
    public static (int X, int Z)? Block(JsonSpan piece) =>
        piece.Member("x")?.Value.Integer is { } x && piece.Member("z")?.Value.Integer is { } z ? ((int)x, (int)z) : null;
}
