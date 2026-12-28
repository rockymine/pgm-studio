using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>A theme loses the field <c>snow</c>, which paint rules replace; there is no way back.</summary>
[Migration(158, "Themes state no snow")]
public sealed class M0158_ThemesStateNoSnow : Migration
{
    /// <inheritdoc/>
    public override void Up() => Execute.WithConnection((conn, tx) => StoredJson.Rewrite(conn, tx, "\"snow\"", Removed));

    /// <inheritdoc/>
    public override void Down() { }

    /// <summary>Takes <c>snow</c> out of every theme of a document.</summary>
    /// <param name="root">The document.</param>
    /// <param name="edits">What is taken out.</param>
    internal static void Removed(JsonSpan root, JsonEdits edits)
    {
        foreach (var holder in root.Objects())
            if (holder.Member("themes") is { Value.IsObject: true } themes)
                foreach (var theme in themes.Value.Members.Select(member => member.Value).Where(theme => theme.IsObject))
                    if (theme.Member("snow") is not null) edits.Remove(theme, ["snow"]);
    }
}
