using PgmStudio.Contracts;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using PgmStudio.Client.Models;
using PgmStudio.Client.Components;
using PgmStudio.Geom;

namespace PgmStudio.Client.Features.Configure;

using Ctx = AuthoringContext;

/// <summary>The first Teams step: who plays, the teams and the islands each one owns.</summary>
public partial class TeamAssignStep
{
    [CascadingParameter] public ConfigureTool Wizard { get; set; } = default!;
    /// <summary>Why the caller may not write this map, or null: a click on an island then assigns nothing.</summary>
    [CascadingParameter(Name = "StudioWriteReason")] public string? WriteReason { get; set; }
    [Inject] private HttpClient Http { get; set; } = default!;
    [Inject] private IJSRuntime JS { get; set; } = default!;


    private readonly List<Ctx.Team> teams = new();
    private int maxPlayers = 12;
    private string? selectedTeamId;
    private List<IslandDto> islands = new();
    private readonly Dictionary<string, string> islandTeams = new();   // island id → team id
    private string? symMode;
    private bool dismissedSuggestion;
    private WorldCanvas? canvas;

    private string Slug => Wizard.Slug;
    private Ctx.Team? Selected => teams.FirstOrDefault(t => t.Id == selectedTeamId);
    private static string Hex(string color) => GameColors.ChatHex(color);

    // Teams the symmetry suggests = its orbit order (rot_90 → 4, mirror/rot_180 → 2); no symmetry → no suggestion.
    private int SuggestedCount => FoldModes.OfWord(symMode)?.Order() is > 1 and var order ? order : 0;
    private bool Alone => Wizard.Intent["starts"] is JsonArray;
    private IReadOnlyList<string> TeamGoals => [.. ConfigurePhases.ObjectiveSlices
        .Where(slice => Wizard.Intent[slice] is JsonArray { Count: > 0 })
        .Select(slice => slice switch { "destroyables" => "monuments", "scoreBoxes" => "score boxes", _ => slice })];
    private string WhoPlaysNote => Alone ? "Every player is on their own. The next step sets the starting points."
        : TeamGoals.Count == 0 ? "Choosing everyone alone takes the teams and their spawns away."
        : $"Delete the {string.Join(" and ", TeamGoals)} first to choose everyone alone. They belong to teams.";
    private bool ShowSuggestion => !Alone && !dismissedSuggestion && teams.Count == 0 && SuggestedCount > 0;
    private IReadOnlyList<GameColors.Color> SuggestedColors => GameColors.FirstTeamColors(SuggestedCount);
    private int IslandsFor(string teamId) => islandTeams.Count(kv => kv.Value == teamId);

    protected override async Task OnInitializedAsync()
    {
        LoadFromIntent();
        symMode = (Wizard.Intent["symmetry"] as JsonObject)?["mode"]?.GetValue<string>();
        islands = await AuthoringContext.LargestIslandsAsync(Http, Slug);
        disagreements = ObjectiveTeams.Disagreements(Wizard.Intent, islands, islandTeams);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
        => await JS.InvokeVoidAsync("studio.icons");

    private void LoadFromIntent()
    {
        teams.Clear();
        teams.AddRange(Ctx.LoadTeams(Wizard.Intent));
        if (Wizard.Intent["maxPlayers"] is JsonValue mv && mv.TryGetValue(out int mp)) maxPlayers = mp;
        islandTeams.Clear();
        if (Wizard.Intent["islandTeams"] is JsonObject it)
            foreach (var kv in it)
                if (kv.Value?.GetValue<string>() is { Length: > 0 } team) islandTeams[kv.Key] = team;
        selectedTeamId = teams.FirstOrDefault()?.Id;
    }

    private async Task OnCanvasReady() => await PaintIslands();

    private async Task PaintIslands()
    {
        if (canvas is null) return;
        var map = islandTeams.ToDictionary(
            kv => kv.Key,
            kv => Hex(teams.FirstOrDefault(t => t.Id == kv.Value)?.Color ?? ""));
        await canvas.SetIslandTeamsAsync(map);
    }

    private async Task SetAlone(bool alone)
    {
        if (alone == Alone || WriteReason is not null || (alone && TeamGoals.Count > 0)) return;
        if (alone)
        {
            foreach (var key in (string[])["teams", "spawns", "islandTeams"]) Wizard.Intent.Remove(key);
            Wizard.Intent["starts"] = new JsonArray();
            WriteMaxPlayers();
        }
        else Wizard.Intent.Remove("starts");
        LoadFromIntent();
        disagreements = ObjectiveTeams.Disagreements(Wizard.Intent, islands, islandTeams);
        Wizard.MarkDirty();
        await PaintIslands();
    }

    // ── teams ────────────────────────────────────────────────────────────────
    private void CreateSuggestedTeams()
    {
        teams.Clear();
        foreach (var c in SuggestedColors)
            teams.Add(new Ctx.Team { Id = Ctx.TeamId(c.Value), Name = c.Label, Color = c.Value });
        selectedTeamId = teams.FirstOrDefault()?.Id;
        WriteTeams();
    }

    /// <summary>The colours a team can still be added in — the sixteen minus the ones already taken. The
    /// author picks one and that colour's team is what gets added, so the id is derived from a colour that
    /// was chosen rather than from whichever came up next.</summary>
    private IReadOnlyList<GameColors.Color> AddableColors
    {
        get
        {
            var taken = teams.Select(t => t.Color).ToHashSet(StringComparer.OrdinalIgnoreCase);
            return [.. GameColors.ChatColors.Where(c => !taken.Contains(c.Value))];
        }
    }

    private void AddTeam(string color)
    {
        if (GameColors.ChatColors.FirstOrDefault(c => c.Value == color) is not { Value.Length: > 0 } c) return;
        if (teams.Any(t => string.Equals(t.Color, c.Value, StringComparison.OrdinalIgnoreCase))) return;
        var team = new Ctx.Team { Id = Ctx.TeamId(c.Value), Name = c.Label, Color = c.Value };
        teams.Add(team);
        selectedTeamId = team.Id;
        WriteTeams();
    }

    private async Task RemoveTeam(Ctx.Team t)
    {
        teams.Remove(t);
        foreach (var isl in islandTeams.Where(kv => kv.Value == t.Id).Select(kv => kv.Key).ToList())
            islandTeams.Remove(isl);
        if (selectedTeamId == t.Id) selectedTeamId = teams.FirstOrDefault()?.Id;
        WriteTeams(); WriteIslandTeams();
        await PaintIslands();
    }

    private void Select(string id) => selectedTeamId = id;

    private void SetName(ChangeEventArgs e) { if (Selected is { } t) { t.Name = e.Value?.ToString() ?? ""; WriteTeams(); } }

    /// <summary>Recolour the selected team, and take its id and its name with the colour. The id is
    /// derived from the colour, so leaving it behind is what strands <c>only-red</c> on a purple team; the
    /// rename runs across the whole intent because every other slice states this team by that id. A colour
    /// whose id another team already holds recolours alone — two teams cannot share an id, and the colour is
    /// the lesser loss.</summary>
    private async Task SetColor(string color)
    {
        if (Selected is not { } team || color.Length == 0 || color == team.Color) return;

        var wasLabel = LabelOf(team.Color);
        var (oldId, newId) = (team.Id, Ctx.TeamId(color));
        team.Color = color;
        if (team.Name == wasLabel) team.Name = LabelOf(color);   // an author's own name is not the colour word

        if (newId != oldId && teams.All(other => other == team || other.Id != newId))
        {
            team.Id = newId;
            foreach (var island in islandTeams.Where(kv => kv.Value == oldId).Select(kv => kv.Key).ToList())
                islandTeams[island] = newId;
            Ctx.RenameTeam(Wizard.Intent, oldId, newId);
            if (selectedTeamId == oldId) selectedTeamId = newId;
            WriteIslandTeams();
        }

        WriteTeams();
        await PaintIslands();
    }

    private static string LabelOf(string color)
        => GameColors.ChatColors.FirstOrDefault(c => c.Value == color).Label ?? "";

    private void SetMaxPlayers(double v) { maxPlayers = (int)v; WriteMaxPlayers(); }

    // ── island assignment ──────────────────────────────────────────────────────
    // Click an island with a team selected → toggle it onto that team (tinting it); clicking its own team
    // again clears it back to neutral.
    private async Task OnAssignIsland(int? islandId)
    {
        if (islandId is not { } id || selectedTeamId is null || WriteReason is not null) return;
        var key = id.ToString();
        if (islandTeams.TryGetValue(key, out var cur) && cur == selectedTeamId) islandTeams.Remove(key);
        else islandTeams[key] = selectedTeamId;
        WriteIslandTeams();
        await PaintIslands();
    }

    // ── intent writers ──────────────────────────────────────────────────────────
    private void WriteTeams()
    {
        Wizard.Intent["teams"] = new JsonArray(teams.Select(t =>
            (JsonNode)new JsonObject { ["id"] = t.Id, ["name"] = t.Name, ["color"] = t.Color }).ToArray());
        Wizard.Intent["maxPlayers"] = maxPlayers;
        Wizard.MarkDirty();
    }

    private void WriteMaxPlayers() { Wizard.Intent["maxPlayers"] = maxPlayers; Wizard.MarkDirty(); }

    private void WriteIslandTeams()
    {
        var o = new JsonObject();
        foreach (var (isl, team) in islandTeams) o[isl] = team;
        Wizard.Intent["islandTeams"] = o;
        Wizard.MarkDirty();
        disagreements = ObjectiveTeams.Disagreements(Wizard.Intent, islands, islandTeams);
    }

    // Objectives confirmed before the islands were reassigned keep their old teams; this says so and moves them
    // (ObjectiveTeams), rather than leaving a wool its old defender's to export.
    private List<string> disagreements = new();

    private void ReassignObjectives()
    {
        ObjectiveTeams.Reassign(Wizard.Intent, islands, islandTeams);
        Wizard.MarkDirty();
        disagreements = ObjectiveTeams.Disagreements(Wizard.Intent, islands, islandTeams);
    }

}
