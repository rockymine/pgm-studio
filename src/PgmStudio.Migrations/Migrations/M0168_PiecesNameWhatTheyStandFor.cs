using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Renames the <c>room</c> of a stored piece to <c>for</c>.</summary>
[Migration(168, "A piece names what it stands for")]
public sealed class M0168_PiecesNameWhatTheyStandFor : Migration
{
    /// <inheritdoc/>
    public override void Up() => Execute.WithConnection((conn, tx) => StoredJson.RewriteMaps(conn, tx, "\"room\"", _ => Carried));

    /// <inheritdoc/>
    public override void Down() { }

    /// <summary>Carries one stored document.</summary>
    internal static void Carried(JsonSpan root, JsonEdits edits)
    {
        if (!root.IsObject || root.Member("dressing")?.Value is not { IsObject: true } dressing || dressing.Member("pieces")?.Value is not { } pieces) return;
        foreach (var piece in pieces.Objects())
            if (piece.Member("room") is { } room) edits.Rename(room, "for");
    }
}
