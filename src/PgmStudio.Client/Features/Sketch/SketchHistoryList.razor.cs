using Microsoft.AspNetCore.Components;
using PgmStudio.Client.Components;
using PgmStudio.Contracts;
using PgmStudio.Vocabulary;

namespace PgmStudio.Client.Features.Sketch;

/// <summary>The History phase's list of the map's changes.</summary>
public partial class SketchHistoryList
{
    [Parameter, EditorRequired] public SketchHistory History { get; set; } = default!;

    /// <summary>The map's changes, oldest first as the studio answers them; null while they are read.</summary>
    private IReadOnlyList<MapChangeDto>? Changes => History.Changes?.Changes;

    /// <summary>What a change is, in its writer's words where they gave some and by what it wrote where not.</summary>
    internal static string Said(MapChangeDto change) =>
        change.Note is { Length: > 0 } note ? note : $"Changed the {Documents(change.Documents)}";

    /// <summary>The documents a change wrote, by the names the tools give them.</summary>
    internal static string Documents(IEnumerable<string> documents) =>
        string.Join(", ", documents.Select(document => document switch
        {
            DocumentNames.Layout => "sketch",
            DocumentNames.Intent => "game settings",
            DocumentNames.Places => "places",
            _ => document,
        }).Distinct());

    /// <summary>Who wrote a change: the person, or the agent and whose token it wrote with.</summary>
    internal static string Who(MapChangeDto change) => Writers.Describe(change.Writer, change.Token);
}
