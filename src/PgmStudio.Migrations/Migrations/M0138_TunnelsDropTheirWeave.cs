using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every stored tunnel loses its weave, which moves nothing until its waves are stated too.</summary>
[Migration(138, "Tunnels drop their weave")]
public sealed class M0138_TunnelsDropTheirWeave : Migration
{
    /// <inheritdoc/>
    public override void Up() => Execute.WithConnection((conn, tx) => StoredJson.Rewrite(conn, tx, "\"weave", Drop));

    /// <inheritdoc/>
    public override void Down() { }

    /// <summary>Takes both words of a weave off every modifier.</summary>
    /// <param name="document">The stored document.</param>
    /// <param name="edits">The edits it is rewritten with.</param>
    /// <exception cref="InvalidOperationException">A tunnel weaves, so its line would move.</exception>
    internal static void Drop(JsonSpan document, JsonEdits edits)
    {
        if (document.Member("modifiers")?.Value is not { IsArray: true } modifiers) return;
        foreach (var modifier in modifiers.Items.Where(modifier => modifier.Member("weave") is not null || modifier.Member("weave_waves") is not null))
        {
            if (modifier.Member("op")?.Value.Text == "tunnel" && modifier.Member("weave")?.Value.Number is not (null or 0)
                && modifier.Member("weave_waves")?.Value is { IsArray: true, Items.Count: > 0 })
                throw new InvalidOperationException(
                    $"The tunnel `{modifier.Member("id")?.Value.Text}` states `weave` with `weave_waves`: write its line as points, then migrate.");
            edits.Remove(modifier, ["weave", "weave_waves"]);
        }
    }
}
