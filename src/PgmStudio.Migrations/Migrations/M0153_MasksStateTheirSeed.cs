using System.Text.Json;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every stored mask that draws and states no seed states the 1 it was read with; there is no way back.</summary>
[Migration(153, "Masks state their seed")]
public sealed class M0153_MasksStateTheirSeed : Migration
{
    private const string Needle = "\"masks\"";
    private static readonly string[] Drawn = ["cell", "voronoi", "noise", "turbulence", "electric"];

    /// <inheritdoc/>
    public override void Up() => Execute.WithConnection((conn, tx) =>
    {
        StoredJson.Rewrite(conn, tx, Needle, Seeded);
        var houses = new List<(long Id, string Paint)>();
        using (var stored = StoredJson.Command(conn, tx, "SELECT id, paint FROM room_style WHERE INSTR(paint, @needle) > 0", [("@needle", Needle)]))
        using (var reader = stored.ExecuteReader())
            while (reader.Read()) houses.Add((reader.GetInt64(0), reader.GetString(1)));
        foreach (var (id, paint) in houses)
            if (StoredJson.Carry(paint, Seeded) is { } updated)
                StoredJson.Run(conn, tx, "UPDATE room_style SET paint = @paint WHERE id = @id", ("@paint", updated), ("@id", id));
    });

    /// <inheritdoc/>
    public override void Down() { }

    /// <summary>Writes the seed into every mask that draws without one.</summary>
    /// <param name="root">The document.</param>
    /// <param name="edits">What changes in it.</param>
    internal static void Seeded(JsonSpan root, JsonEdits edits)
    {
        foreach (var mask in root.Objects().SelectMany(holder => holder.Member("masks")?.Value.Items ?? []).Where(mask => mask.IsObject))
        {
            if (mask.Member("kind")?.Value.Text is not { } kind || !Drawn.Contains(kind)) continue;
            if (mask.Member("seed") is not { } seed) edits.Insert(mask.End - 1, ",\"seed\":1");
            else if (seed.Value.Type == JsonTokenType.Null) edits.Replace(seed.Value, "1");
        }
    }
}
