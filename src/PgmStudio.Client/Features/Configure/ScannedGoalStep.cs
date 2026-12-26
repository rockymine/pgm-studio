using System.Net.Http;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using PgmStudio.Client.Models;
using PgmStudio.Contracts;
using PgmStudio.Geom;

namespace PgmStudio.Client.Features.Configure;

using Ctx = AuthoringContext;

/// <summary>A step that confirms the goals the world scan proposes, or places one on a drawn footprint: the cores
/// and the monuments.</summary>
public abstract class ScannedGoalStep<TGoal> : ComponentBase where TGoal : ScannedGoal
{
    [CascadingParameter] public ConfigureTool Wizard { get; set; } = default!;
    [Inject] protected HttpClient Http { get; set; } = default!;
    [Inject] protected IJSRuntime JS { get; set; } = default!;

    protected readonly List<Ctx.Team> teams = new();
    protected List<TGoal> goals = new();
    protected bool loading = true;
    protected int selected = -1;
    protected WorldCanvas? canvas;

    private List<IslandDto> islands = new();
    private readonly Dictionary<string, string> islandTeams = new();
    private List<TGoal> detected = new();

    protected string Slug => Wizard.Slug;
    protected TGoal? Selected => selected >= 0 && selected < goals.Count ? goals[selected] : null;
    private Ctx.Team? TeamOf(string id) => teams.FirstOrDefault(team => team.Id == id);
    protected string TeamName(string id) => TeamOf(id)?.Name ?? id;
    protected string TeamHex(string id) => GameColors.DyeHex(TeamOf(id)?.Color ?? "");

    /// <summary>The word of the suggestion route, with which the canvas ids start.</summary>
    protected abstract string Word { get; }

    /// <summary>What a person calls one of these goals.</summary>
    protected abstract string Label { get; }

    /// <summary>The goals the intent holds.</summary>
    protected abstract List<TGoal> Stated();

    /// <summary>Writes <see cref="goals"/> into the intent.</summary>
    protected abstract void State();

    /// <summary>The route that answers the scan's proposals.</summary>
    protected abstract string Suggestions { get; }

    /// <summary>The scan's proposals at a route, each with its volume and what the scan read of it.</summary>
    protected abstract Task<List<TGoal>> AskAsync(string route);

    /// <summary>A goal placed by hand on a footprint, with the step's defaults.</summary>
    protected abstract TGoal Placed(ColumnRect drawn);

    /// <summary>How many courses a goal placed by hand stands tall.</summary>
    protected abstract int CoursesOf(TGoal goal);

    /// <summary>Proposals the intent does not hold yet, told apart by their volume.</summary>
    protected IEnumerable<TGoal> Unconfirmed => detected.Where(found => goals.All(goal => goal.Volume != found.Volume));

    protected override async Task OnInitializedAsync()
    {
        teams.AddRange(Ctx.LoadTeams(Wizard.Intent));
        foreach (var kv in Ctx.LoadIslandTeams(Wizard.Intent)) islandTeams[kv.Key] = kv.Value;
        goals = Stated();
        if (goals.Count > 0) selected = 0;
        islands = await Ctx.LoadIslandsAsync(Http, Slug);
        await LoadSuggestionsAsync(null);
        loading = false;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender) => await JS.InvokeVoidAsync("studio.icons");

    protected Task OnCanvasReady() => Paint();

    protected void OnCanvasSelect(string? id) => selected = CanvasShapes.PlaceOf(id, $"{Word}-", goals.Count) ?? selected;

    protected void Select(int i) => selected = i;

    private async Task LoadSuggestionsAsync(ColumnRect? box)
    {
        try
        {
            var route = Suggestions;
            if (box is { } b) route += $"?box={b.MinX},0,{b.MinZ},{b.MaxX},256,{b.MaxZ}";
            detected = await AskAsync(route);
            foreach (var goal in detected)
                if (goal.Volume is { } volume)
                {
                    goal.Owner = TeamAt(volume.CentreX, volume.CentreZ);
                    (goal.AnchorX, goal.AnchorY, goal.AnchorZ) = (volume.CentreX, volume.MinY, volume.CentreZ);
                }
        }
        catch { detected = new(); }
    }

    private string TeamAt(double x, double z) => Ctx.IslandTeamAt(x, z, islands, islandTeams) ?? "";

    protected async Task DetectMapWide()
    {
        loading = true; StateHasChanged();
        await LoadSuggestionsAsync(null);
        loading = false;
        await Paint();
    }

    /// <summary>Confirms every proposal inside a drawn box, or places a goal on its footprint where it holds none.</summary>
    protected async Task OnBoxDrawn((double MinX, double MinZ, double MaxX, double MaxZ) rect)
    {
        var drawn = Ctx.DrawnBlocks(rect.MinX, rect.MinZ, rect.MaxX, rect.MaxZ);

        await LoadSuggestionsAsync(drawn);
        var fresh = Unconfirmed.ToList();
        if (fresh.Count > 0) foreach (var proposal in fresh) Add(proposal);
        else await AddManualAsync(drawn);

        Write();
        await Paint();
    }

    protected void Confirm(TGoal proposal) { Add(proposal); Write(); _ = Paint(); }

    protected void ConfirmAll()
    {
        foreach (var proposal in Unconfirmed.ToList()) Add(proposal);
        Write();
        _ = Paint();
    }

    /// <summary>Takes a goal into the list and picks it.</summary>
    protected virtual void Add(TGoal goal)
    {
        goals.Add(goal);
        selected = goals.Count - 1;
    }

    private async Task AddManualAsync(ColumnRect drawn)
    {
        var goal = Placed(drawn);
        (goal.AnchorX, goal.AnchorZ) = (drawn.CentreX, drawn.CentreZ);
        goal.Owner = TeamAt(goal.AnchorX, goal.AnchorZ);
        if (await ColumnFloor.RestingYAsync(Http, Slug, goal.AnchorX, goal.AnchorZ) is { } restingY)
        {
            var baseY = goal.At ?? restingY + goal.Over;
            goal.AnchorY = restingY;
            goal.Volume = drawn.Box(baseY, baseY + CoursesOf(goal) - 1);
        }
        Add(goal);
    }

    protected void SetOwner(TGoal goal, string team) { goal.Owner = team; Write(); _ = Paint(); }

    protected void SetName(TGoal goal, string name) { goal.Name = name.Trim(); Write(); }

    protected void Remove(TGoal goal)
    {
        goals.Remove(goal);
        selected = Math.Min(selected, goals.Count - 1);
        Write();
        _ = Paint();
    }

    protected void Write() { State(); Wizard.MarkDirty(); }

    /// <summary>Where a goal stands, as its row in the suggestions names it.</summary>
    protected static string Where(TGoal goal) =>
        goal.Volume is { } volume ? $"{volume.MinX}, {volume.MinY}, {volume.MinZ}" : "Not placed";

    private async Task Paint()
    {
        if (canvas is null) return;
        var shapes = new List<object>();
        for (var i = 0; i < goals.Count; i++)
            if (goals[i] is { Volume: { } volume, Owner: var owner })
                shapes.Add(CanvasShapes.Volume($"{Word}-{i}", volume, TeamHex(owner),
                    $"{Label} · {(string.IsNullOrEmpty(owner) ? "no team" : TeamName(owner))}", i == selected));
        var n = 0;
        foreach (var proposal in Unconfirmed)
            if (proposal.Volume is { } volume)
                shapes.Add(CanvasShapes.Volume($"{Word}-proposal-{n++}", volume, "#8a8f98", $"Suggested {Label.ToLowerInvariant()}", false));
        await canvas.SetAuthorRegionsAsync(shapes);
    }
}
