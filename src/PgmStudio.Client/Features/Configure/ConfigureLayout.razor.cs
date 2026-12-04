using Microsoft.AspNetCore.Components;

namespace PgmStudio.Client.Features.Configure;

public partial class ConfigureLayout
{
    [Parameter] public string? MapName { get; set; }
    /// <summary>The map the page is open on; null on the import, which has none yet.</summary>
    [Parameter] public string? Slug { get; set; }
    /// <summary>The word to show for the tool where it is not Configure (the import).</summary>
    [Parameter] public string? ProgressLabel { get; set; }
    [Parameter] public string ActivePhaseId { get; set; } = "";
    /// <summary>The rail's phases, in order. Supplied by the page rather than read off the catalog, because
    /// a map's phase list is its own — the landing shows the full set, a configured map shows the phases it
    /// actually has. <see cref="Furthest"/> indexes into this list.</summary>
    [Parameter] public IReadOnlyList<ConfigurePhase> Phases { get; set; } = ConfigurePhases.All;
    /// <summary>Highest phase index reached — phases past it are locked/dimmed. Use -1 to lock all (landing).</summary>
    [Parameter] public int Furthest { get; set; }
    /// <summary>The furthest phase a click may open, at or past <see cref="Furthest"/>; below it, Furthest.</summary>
    [Parameter] public int Reach { get; set; } = -1;

    /// <summary>The open phase's name and steps, which the rail lists under it.</summary>
    [Parameter] public string PhaseTitle { get; set; } = "";
    [Parameter] public IReadOnlyList<string> Steps { get; set; } = Array.Empty<string>();
    [Parameter] public int CurrentStep { get; set; }
    /// <summary>Highest step the author may jump to from the rail — later steps are drawn but closed.
    /// Default unlimited (every step is freely navigable).</summary>
    [Parameter] public int MaxStep { get; set; } = int.MaxValue;

    [Parameter] public bool BackEnabled { get; set; }
    [Parameter] public bool NextEnabled { get; set; } = true;
    [Parameter] public string NextLabel { get; set; } = "Next";
    [Parameter] public bool NextBusy { get; set; }
    [Parameter] public string? NextBusyLabel { get; set; }
    /// <summary>Next writes rather than moves (the import scan), so it is closed where the caller may not write.</summary>
    [Parameter] public bool NextWrites { get; set; }
    [Parameter] public bool NextBuilds { get; set; }
    /// <summary>Editor bar save indicator text (Saved · Saving… · Unsaved); null/empty hides it (e.g. the
    /// landing, which has no save model).</summary>
    [Parameter] public string? SaveStatus { get; set; }

    [Parameter] public EventCallback<string> OnJumpPhase { get; set; }
    [Parameter] public EventCallback<int> OnStep { get; set; }
    [Parameter] public EventCallback OnBack { get; set; }
    [Parameter] public EventCallback OnNext { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }
}
