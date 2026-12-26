using System.Text.Json;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>A tunnel's floor is what its points state, so the four words that moved it go; there is no way back.</summary>
[Migration(149, "Tunnel floors stand in their points")]
public sealed class M0149_TunnelFloorsStandInTheirPoints : Migration
{
    private static readonly string[] Words = ["sag", "undulation", "max_climb", "level_mouths"];

    /// <inheritdoc/>
    public override void Up() => Execute.WithConnection((conn, tx) => StoredJson.Rewrite(conn, tx, "\"modifiers\"", Drop));

    /// <inheritdoc/>
    public override void Down() { }

    /// <summary>Takes the four words off every modifier.</summary>
    /// <param name="document">A layout or refinement.</param>
    /// <param name="edits">Where the removals are collected.</param>
    /// <exception cref="InvalidOperationException">A tunnel states a word that moves its floor.</exception>
    internal static void Drop(JsonSpan document, JsonEdits edits)
    {
        if (document.Member("modifiers")?.Value is not { IsArray: true } modifiers) return;
        foreach (var modifier in modifiers.Items.Where(modifier => Words.Any(word => modifier.Member(word) is not null)))
        {
            if (modifier.Member("op")?.Value.Text == "tunnel" && Words.FirstOrDefault(word => Moves(modifier, word)) is { } stated)
                throw new InvalidOperationException(
                    $"The tunnel `{modifier.Member("id")?.Value.Text}` states `{stated}`: write its floor into the points of its line, then migrate.");
            edits.Remove(modifier, Words);
        }
    }

    private static bool Moves(JsonSpan tunnel, string word) =>
        tunnel.Member(word)?.Value is { } value
        && value.Type is not (JsonTokenType.Null or JsonTokenType.False)
        && value.Number is not 0
        && !(word == "sag" && tunnel.Member("brush")?.Value.Text != "tube");
}
