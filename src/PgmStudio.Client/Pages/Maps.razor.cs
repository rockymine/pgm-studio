using System.Net.Http.Json;
using Microsoft.JSInterop;
using Microsoft.AspNetCore.Components;
using PgmStudio.Client.Components;
using PgmStudio.Client.Models;
using PgmStudio.Contracts;
using PgmStudio.Vocabulary;

namespace PgmStudio.Client.Pages;

public partial class Maps
{
    /// <summary>The progress a map stands at, or absent for every progress.</summary>
    [SupplyParameterFromQuery] public string? Progress { get; set; }

    /// <summary>The authors picked, by name; a map credited to any one of them is shown.</summary>
    [SupplyParameterFromQuery(Name = "author")] public string[]? Author { get; set; }

    /// <summary>The gamemodes picked, each a gamemode word or <see cref="NoGamemode"/>; a map played for any
    /// one of them is shown.</summary>
    [SupplyParameterFromQuery(Name = "gamemode")] public string[]? Gamemode { get; set; }

    /// <summary>Where the maps shown came from, one of <see cref="Origins"/>, or absent for both.</summary>
    [SupplyParameterFromQuery(Name = "origin")] public string? Origin { get; set; }

    [SupplyParameterFromQuery(Name = "sort")] public string? Sort { get; set; }

    private const string NoGamemode = "none";

    /// <summary>The progress words a map is filtered by. Configure is the last: a map whose progress is
    /// <see cref="MapProgress.Edit"/>, which only the corpus import sets, is listed under it, the tool its row
    /// opens.</summary>
    private static readonly (string Word, string Label)[] ProgressWords =
    [
        (MapProgress.Sketch, "Sketch"), (MapProgress.Configure, "Configure"),
    ];

    private const string Imported = "imported";

    /// <summary>Where a map came from: drawn in the studio, or imported from a world (<see cref="MapLayers.Imported"/>).</summary>
    private static readonly (string Word, string Label)[] Origins = [("studio", "Studio"), (Imported, "Imported")];

    private static readonly (string Title, bool Agents)[] AuthorGroups = [("Agents", true), ("Users", false)];

    private static readonly IReadOnlyList<SelectOption> SortOptions =
    [
        new("changed", "Last changed"), new("name", "Name"), new("author", "Author"), new("progress", "Progress"),
    ];

    private List<MapSummary>? maps;
    private string search = "";
    private string authorSearch = "";
    private string? loadError;

    private string? CurrentProgress => ProgressWords.Any(entry => entry.Word == Progress) ? Progress : null;
    private string? CurrentOrigin => Origins.Any(entry => entry.Word == Origin) ? Origin : null;
    private string SortKey => SortOptions.Any(o => o.Value == Sort) ? Sort! : "changed";
    private IReadOnlyList<string> Picked => Author ?? [];
    private IReadOnlyList<string> PickedGamemodes => Gamemode ?? [];
    private bool Filtering => CurrentProgress is not null || CurrentOrigin is not null || Picked.Count > 0 || PickedGamemodes.Count > 0;


    private void Open(MapSummary map)
    {
        if (MapLayers.Opens(map) is { } layer) Nav.NavigateTo($"maps/{map.Slug}/{layer}");
    }

    private static string LayerTitle(string layer) => layer switch
    {
        MapProgress.Sketch => "Open the sketch",
        _ => "Open in Configure",
    };

    /// <summary>A credit with no account behind it, which is how an agent is credited.</summary>
    private static bool IsAgent(MapAuthorDto author) => string.IsNullOrEmpty(author.Uuid);

    private MapAuthorDto? CreditNamed(string name) =>
        maps?.SelectMany(MapLayers.Credited).FirstOrDefault(author => MapLayers.NameOf(author) == name);

    /// <summary>Every credited author of one kind whose name matches the author search, in name order.</summary>
    private IReadOnlyList<string> AuthorsIn(bool agents) =>
        maps is null ? [] :
        [.. maps.SelectMany(MapLayers.Credited)
            .Where(author => IsAgent(author) == agents)
            .Select(MapLayers.NameOf)
            .Where(name => name.Contains(authorSearch.Trim(), StringComparison.OrdinalIgnoreCase))
            .Distinct()
            .Order(StringComparer.OrdinalIgnoreCase)];

    /// <summary>The gamemodes any map is played for, in the order the studio names them.</summary>
    private IReadOnlyList<string> GamemodesPresent =>
        maps is null ? [] : [.. maps.SelectMany(map => map.Gamemodes).Distinct().Order(StringComparer.Ordinal)];

    /// <summary>A gamemode by its full name, and the filter's entry for a map with none.</summary>
    private static string GamemodeLabel(string gamemode) =>
        gamemode == NoGamemode ? "No gamemode" : GamemodeNames.NameOf(gamemode);

    /// <summary>Whether a map passes every filter, or — for a count — every filter but <paramref name="skip"/>,
    /// with the one value given in its place.</summary>
    private bool Passes(MapSummary map, string? skip = null, string? progress = null, string? author = null, string? gamemode = null,
        string? origin = null)
    {
        var credits = MapLayers.Credited(map);
        var progressIs = skip == "progress" ? progress : CurrentProgress;
        if (progressIs is not null && MapLayers.ProgressOf(map) != progressIs) return false;

        var originIs = skip == "origin" ? origin : CurrentOrigin;
        if (originIs is not null && MapLayers.Imported(map) != (originIs == Imported)) return false;

        IReadOnlyList<string> authors = skip == "author" ? author is null ? [] : [author] : Picked;
        if (authors.Count > 0 && !credits.Any(credit => authors.Contains(MapLayers.NameOf(credit)))) return false;

        IReadOnlyList<string> gamemodes = skip == "gamemode" ? gamemode is null ? [] : [gamemode] : PickedGamemodes;
        if (gamemodes.Count > 0 && !gamemodes.Any(word => word == NoGamemode ? map.Gamemodes.Count == 0 : map.Gamemodes.Contains(word)))
            return false;

        if (!string.IsNullOrWhiteSpace(search))
        {
            var text = map.Name + " " + map.Slug + " " + string.Join(" ", credits.Select(MapLayers.NameOf));
            if (!text.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase)) return false;
        }
        return true;
    }

    private int Count(string skip, string? progress = null, string? author = null, string? gamemode = null, string? origin = null) =>
        maps?.Count(map => Passes(map, skip, progress, author, gamemode, origin)) ?? 0;

    private List<MapSummary> Shown
    {
        get
        {
            var shown = (maps ?? []).Where(map => Passes(map));
            return SortKey switch
            {
                "name" => [.. shown.OrderBy(map => map.Name, StringComparer.OrdinalIgnoreCase)],
                "author" => [.. shown.OrderBy(map => MapLayers.Credited(map).Select(MapLayers.NameOf).FirstOrDefault() ?? "￿", StringComparer.OrdinalIgnoreCase)
                                     .ThenBy(map => map.Name, StringComparer.OrdinalIgnoreCase)],
                "progress" => [.. shown.OrderBy(map => Array.IndexOf(MapProgress.All, MapLayers.ProgressOf(map))).ThenByDescending(map => map.UpdatedAt)],
                _ => [.. shown.OrderByDescending(map => map.UpdatedAt)],
            };
        }
    }

    /// <summary>Change one filter in the address, which the page reads every filter from.</summary>
    private void Go(string key, string? value) =>
        Nav.NavigateTo(Nav.GetUriWithQueryParameter(key, value), replace: true);

    private void SetSort(string key) => Go("sort", key == "changed" ? null : key);

    private void ToggleAuthor(string name) =>
        SetList("author", Picked.Contains(name) ? [.. Picked.Where(picked => picked != name)] : [.. Picked, name]);

    /// <summary>Pick, or drop, every author of a group at once.</summary>
    private void PickAll(IReadOnlyList<string> group, bool on) =>
        SetList("author", on ? [.. Picked.Union(group)] : [.. Picked.Except(group)]);

    private void ToggleGamemode(string gamemode) =>
        SetList("gamemode", PickedGamemodes.Contains(gamemode)
            ? [.. PickedGamemodes.Where(picked => picked != gamemode)]
            : [.. PickedGamemodes, gamemode]);

    /// <summary>Write a filter that holds several values to the address; an empty one leaves it.</summary>
    private void SetList(string key, string[] values) =>
        Nav.NavigateTo(Nav.GetUriWithQueryParameters(new Dictionary<string, object?>
        {
            [key] = values.Length == 0 ? null : values,
        }), replace: true);

    private void ClearFilters()
    {
        search = "";
        authorSearch = "";
        Nav.NavigateTo(Nav.GetUriWithQueryParameters(new Dictionary<string, object?>
        {
            ["progress"] = null, ["origin"] = null, ["author"] = null, ["gamemode"] = null,
        }), replace: true);
    }

    /// <summary>Whether the caller is an admin, who may mark a map as made by an agent.</summary>
    private bool admin;

    protected override async Task OnInitializedAsync()
    {
        admin = await Access.IsAdminAsync();
        await LoadAsync();
    }

    /// <summary>Mark <paramref name="map"/> as made by an agent, or not (<c>docs/access.md</c>, <i>Agent-made
    /// maps</i>), and read the list again.</summary>
    private async Task MarkAgentMadeAsync(MapSummary map, bool agentMade)
    {
        using var response = await Http.PatchAsJsonAsync($"api/map/{map.Slug}/agent-made", new MapAgentMadeRequest(agentMade));
        loadError = response.IsSuccessStatusCode ? null : await ServerRefusal.SentenceAsync(response);
        if (response.IsSuccessStatusCode) await LoadAsync();
    }

    private async Task LoadAsync()
    {
        maps = null;
        loadError = null;
        try { maps = await Http.GetFromJsonAsync<List<MapSummary>>("api/maps"); }
        catch (HttpRequestException) { loadError = "Couldn't load the maps. Reload the page to try again."; }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender) => await JS.InvokeVoidAsync("studio.icons");
}
