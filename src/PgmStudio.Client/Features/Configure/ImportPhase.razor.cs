using PgmStudio.Contracts;
using PgmStudio.Client.Components;
using PgmStudio.Vocabulary;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using PgmStudio.Geom;

namespace PgmStudio.Client.Features.Configure;

// Import phase (Configure phase-zero): the Source → Found → Plan flow that creates a map from a
// terrain-only world and hands off to the Configure wizard. Hosted by ConfigureTool on /maps/new. Source
// lists importable world folders; Next scans the chosen world into MariaDB; Found shows the detection
// brief over the reused world canvas, with each finding selectable for a detail explanation; Plan starts
// the wizard at Identity.
public partial class ImportPhase : IAsyncDisposable
{
    [Inject] private NavigationManager Nav { get; set; } = default!;
    [Inject] private IJSRuntime JS { get; set; } = default!;
    [Inject] private HttpClient Http { get; set; } = default!;
    [Inject] private StudioAccess Access { get; set; } = default!;


    private static readonly string[] Steps = ["Source", "Found", "Phases"];

    private List<ImportCandidateDto> candidates = new();
    /// <summary>Whether this studio reads worlds off its own disk: only one running on its author's machine
    /// (<see cref="AccessModes.Open"/>), since nobody else can put a folder there.</summary>
    private bool localFolders;
    private ImportCandidateDto? selected;
    private int step;
    private bool importing;
    private string? error;

    // URL-import source (the parallel "From a download link" path) — its own input + spinner, separate
    // from the folder scan. A successful fetch lands on Found with no folder `selected`, so the brief's
    // source label/count come from the slug + mca count the endpoint returned (SourceFolder/RegionFiles).
    private string urlInput = "";
    private bool importingUrl;
    private int mcaFiles;

    // Found brief — the scan (import-folder) returns the world-feature counts; symmetry is fetched after.
    private string? importedSlug;   // the map slug the scan created (canvas + endpoints + Start)
    private int woolBlocks, resourceBlocks, chestItems, spawnerBlocks, monumentCandidates, islandCount;
    private string? symType;   // symmetry + suggested teams are shown as inline facts, not selectable findings

    // Found detail brief — the currently-selected finding (left list) drives the right detail panel.
    private string selectedFinding = "islands";
    private List<IslandDto> islands = new();
    private List<WoolColorCountDto> woolColors = new();
    private List<ResourceTypeCountDto> resourceTypes = new();
    private int chestCount;   // distinct chests (chestItems is the per-slot item total)

    // The findings listed in the left panel; selecting one explains it on the right.
    private sealed record Finding(string Key, string Icon, string Label, string Group);
    private static readonly Finding[] Findings =
    [
        new("islands",   "layers",  "Islands",         "detected"),
        new("wool",      "palette", "Wool blocks",     "built"),
        new("monuments", "flag",    "Wool monuments",  "built"),
        new("resources", "gem",     "Resource blocks", "built"),
        new("chests",    "box",     "Chests",          "built"),
        new("spawners",  "bug",     "Spawners",        "built"),
    ];

    private ElementReference svgRef, wrapRef;
    private IJSObjectReference? canvasHandle;

    private bool OnSource => step == 0;
    private bool OnFound => step == 1;
    private bool OnPlan => step == 2;

    // The scanned world's source label + region-file count for the Found brief — a folder candidate when
    // one was picked, else the URL import's slug + extracted .mca count.
    private string SourceFolder => selected?.Folder ?? importedSlug ?? "";
    private int SourceRegionFiles => selected?.RegionFiles ?? mcaFiles;

    // The scan is what unlocks Found + Plan: before it only Source is reachable; after it the user can
    // move freely across all three (a processed world has its whole brief ready). Re-picking a different
    // world on Source clears the scan, re-locking the later steps until it's scanned again.
    private bool Scanned => importedSlug is not null;
    private int MaxStep => Scanned ? 2 : 0;

    private bool BackEnabled => step > 0;
    private bool NextEnabled => OnSource ? selected is not null
                             : OnPlan ? importedSlug is not null
                             : true;
    private string NextLabel => OnSource ? "Scan world"
                             : OnPlan ? "Start setup"
                             : "Next";

    // Team count the symmetry implies — its orbit order (rot_90 → 4-fold; mirror/rot_180 → 2); no symmetry → null.
    private int? SuggestedTeams => FoldModes.OfWord(symType)?.Order() is > 1 and var order ? order : null;

    // The symmetry the scan found, and the team count it suggests.
    private string SymmetryFound => symType is null
        ? "Symmetry: none found, so teams are set up by hand."
        : $"Symmetry: {PgmStudio.Client.Models.SymmetryInfo.Label(symType)}, suggesting {SuggestedTeams} teams.";

    private void SelectFinding(string key) => selectedFinding = key;
    private Finding? Find(string key) => Findings.FirstOrDefault(f => f.Key == key);
    private string FindingIcon(string key) => Find(key)?.Icon ?? "info";
    private string FindingLabel(string key) => Find(key)?.Label ?? "";

    // The short value shown on a finding's row + its detail header (the "what we found" at a glance).
    private string FindingTag(string key) => key switch
    {
        "islands"   => islandCount.ToString(),
        "wool"      => woolBlocks.ToString(),
        "monuments" => $"{monumentCandidates} candidates",
        "resources" => resourceBlocks.ToString(),
        "chests"    => chestCount.ToString(),
        "spawners"  => spawnerBlocks.ToString(),
        _ => "",
    };

    // How a finding was detected and what it means — the right panel's explanation.
    private string FindingExplanation(string key) => key switch
    {
        "islands"   => "Separate areas of ground found in the world. Stray ones are excluded in the World phase.",
        "wool"      => "Wool already placed in the world, grouped by colour. The Wools phase turns them into objectives.",
        "monuments" => "Places a captured wool is likely placed, found from the blocks around them. The Wools phase confirms them.",
        "resources" => "Ore and other resource blocks in the ground, by type.",
        "chests"    => $"Chests in the world, holding {chestItems} item stacks in total.",
        "spawners"  => "Mob and wool spawners in the world. Wool spawners can supply objectives.",
        _ => "",
    };

    // What each phase does, in a sentence — leads with the studio's automation so the card sells the help.
    private static string PlanBlurb(string phaseId) => phaseId switch
    {
        "info"   => "Name the map and credit its authors. Version, gamemode and objective are set automatically.",
        "world"  => "Confirm the detected islands and symmetry. The symmetry suggests how many teams to create.",
        "teams"  => "Set up one team's islands, spawn and protection. Every other team gets a symmetry copy.",
        "build"  => "Set the build ceiling and mark where players can build over the void. Island ground is already buildable.",
        "wools"  => "Choose the wool colours and place wool monuments. Capture rules and wool room protection are added automatically.",
        "dtm"    => "Confirm the monuments found in the world, or add your own.",
        "cores"  => "Confirm the cores found in the world and set how far their lava must fall.",
        "flags"  => "Confirm the banners found in the world as flag posts, or place your own.",
        "review" => "Automatic checks make sure the map is playable. Then export the map.xml.",
        _ => "",
    };

    protected override async Task OnInitializedAsync()
    {
        localFolders = (await Access.MeAsync()).Mode == AccessModes.Open;
        if (!localFolders) return;
        try
        {
            candidates = await Http.GetFromJsonAsync<List<ImportCandidateDto>>("api/maps/import-candidates") ?? [];
            selected = candidates.FirstOrDefault();
        }
        catch { error = "Couldn't load the list of worlds. Reload the page to try again."; }
    }

    private void Select(ImportCandidateDto c)
    {
        if (selected == c) return;
        selected = c; error = null;
        // Picking a different world than the one already scanned drops that scan's brief, so Found/Plan
        // re-lock and the canvas/panels can't show a world other than the one currently selected.
        if (Scanned && importedSlug != c.Slug) ResetScan();
    }

    private void JumpStep(int j) { if (j >= 0 && j <= MaxStep && j != step) SetStep(j); }

    private void Back() { if (step > 0) SetStep(step - 1); }

    private async Task Next()
    {
        // Scanned already (a folder re-visit or a completed URL import) just advances; otherwise scan first.
        if (OnSource) { if (Scanned || await EnsureScan()) SetStep(1); }
        else if (OnFound) SetStep(2);
        else if (importedSlug is not null) Nav.NavigateTo($"maps/{importedSlug}/configure");
    }

    /// <summary>Fetch + import a world from a download link (allow-listed host, server-side) and load its
    /// brief — the URL twin of <see cref="EnsureScan"/>. On success there is no folder <c>selected</c>, so
    /// the brief's source label comes from the returned slug + .mca count; advances to Found.</summary>
    private async Task ImportFromUrl()
    {
        var url = urlInput.Trim();
        if (url.Length == 0 || importingUrl) return;

        importingUrl = true; error = null; StateHasChanged();
        try
        {
            var resp = await Http.PostAsJsonAsync("api/map/import-url",
                new Dictionary<string, object?> { ["url"] = url });
            if (!resp.IsSuccessStatusCode) { error = await ErrorMessage(resp, "Couldn't import the world. Check the link and try again."); return; }

            var scan = await resp.Content.ReadFromJsonAsync<WorldScanDto>();
            selected = null;   // a URL world is not a local folder candidate — drop any prior pick
            selectedFinding = "islands";
            ShowScan(scan);
            mcaFiles = scan?.McaFiles ?? 0;   // the archive count, which only this route can answer

            await LoadBrief();
            SetStep(1);
        }
        catch { error = "Couldn't import the world. Check the link and try again."; }
        finally { importingUrl = false; StateHasChanged(); }
    }

    // Both import routes answer WorldFeatureWriter's own counts, so the brief reads them once rather than
    // once per door. A scan that wrote nothing answers eight zeroes rather than a missing key.
    private void ShowScan(WorldScanDto? scan)
    {
        importedSlug = scan?.Slug;
        woolBlocks = scan?.WoolBlocks ?? 0; resourceBlocks = scan?.ResourceBlocks ?? 0;
        chestItems = scan?.ChestItems ?? 0; spawnerBlocks = scan?.SpawnerBlocks ?? 0;
        monumentCandidates = scan?.MonumentCandidates ?? 0; islandCount = scan?.Islands ?? 0;
    }

    // Surface the endpoint's own message (host not allowed / https required / already exists …) when it
    // sends one, so the allow-list and validation failures read clearly; else fall back to the step's own sentence.
    private static async Task<string> ErrorMessage(HttpResponseMessage resp, string fallback)
    {
        try
        {
            var refusal = await resp.Content.ReadFromJsonAsync<RefusalDto>();
            if (refusal?.Error is { Length: > 0 } msg) return char.ToUpperInvariant(msg[0]) + msg[1..] + ".";
        }
        catch { /* non-JSON body: fall through to the fallback */ }
        return fallback;
    }

    // Single funnel for every step change: tear the canvas down the moment we leave Found so the next
    // visit re-mounts on the freshly-keyed <svg> (the workspace is @key'd, so its svg ref is recreated).
    private void SetStep(int to)
    {
        if (step == 1 && to != 1 && canvasHandle is not null) _ = DisposeCanvas();
        step = to;
    }

    // Drop a scan's brief (its slug + counts + canvas) so the import resets to "pick a world".
    private void ResetScan()
    {
        if (canvasHandle is not null) _ = DisposeCanvas();
        importedSlug = null;
        woolBlocks = resourceBlocks = chestItems = spawnerBlocks = monumentCandidates = islandCount = mcaFiles = 0;
        symType = null; selectedFinding = "islands";
        islands = new(); woolColors = new(); resourceTypes = new(); chestCount = 0;
        if (step != 0) step = 0;
    }

    /// <summary>Scan the selected world into MariaDB (once per session) and load its detection brief.</summary>
    private async Task<bool> EnsureScan()
    {
        if (selected is null) return false;
        if (importedSlug == selected.Slug) return true;   // already scanned this session

        importing = true; error = null; StateHasChanged();
        try
        {
            var resp = await Http.PostAsJsonAsync("api/map/import-folder",
                new Dictionary<string, object?> { ["folder"] = selected.Folder });
            if (resp.IsSuccessStatusCode)
            {
                ShowScan(await resp.Content.ReadFromJsonAsync<WorldScanDto>());
            }
            else if (resp.StatusCode == HttpStatusCode.Conflict)
            {
                importedSlug = selected.Slug;   // already a map — show what we can
            }
            else { error = "Couldn't scan the world. Try again."; return false; }

            await LoadBrief();
            return true;
        }
        catch { error = "Couldn't scan the world. Try again."; return false; }
        finally { importing = false; StateHasChanged(); }
    }

    /// <summary>Load the per-finding detail data for the brief (symmetry, islands, wool/resource breakdowns).</summary>
    private Task LoadBrief() => Task.WhenAll(LoadSymmetry(), LoadIslands(), LoadScanSummary());

    private async Task LoadSymmetry()
    {
        symType = null;
        try
        {
            var resp = await Http.GetAsync($"api/map/{importedSlug}/symmetry");
            if (!resp.IsSuccessStatusCode) return;
            symType = (await resp.Content.ReadFromJsonAsync<SymmetryDto>())?.Primary?.Type;
        }
        catch { /* leave the symmetry fact blank if it can't be computed */ }
    }

    private async Task LoadIslands()
    {
        islands = importedSlug is null ? []
            : [.. (await AuthoringContext.LoadIslandsAsync(Http, importedSlug)).OrderByDescending(i => i.BlockCount)];
    }

    private async Task LoadScanSummary()
    {
        woolColors = new(); resourceTypes = new(); chestCount = 0;
        try
        {
            var summary = await Http.GetFromJsonAsync<ScanSummaryDto>($"api/map/{importedSlug}/scan-summary");
            chestCount = summary?.ChestCount ?? 0;
            woolColors = [.. summary?.WoolColors ?? []];
            resourceTypes = [.. summary?.ResourceTypes ?? []];
        }
        catch { /* breakdowns just stay empty */ }
    }

    private bool canvasBusy;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await JS.InvokeVoidAsync("studio.icons");
        await SyncCanvas();
    }

    // Reconcile the reused world canvas with the current step. Re-reads the live state AFTER the
    // studio.icons await (so a step change mid-await is honoured) and serialises with a busy flag so two
    // close renders can't double-mount onto the same <svg>. The handle is nulled the instant we leave
    // Found (SetStep), so re-entry always re-mounts on the recreated svg ref rather than a detached one.
    private async Task SyncCanvas()
    {
        if (canvasBusy) return;
        canvasBusy = true;
        try
        {
            if (OnFound && importedSlug is not null)
            {
                if (canvasHandle is null)
                    canvasHandle = await JS.InvokeAsync<IJSObjectReference>("studio.mountScan", svgRef, wrapRef, importedSlug);
            }
            else if (canvasHandle is not null)
            {
                await DisposeCanvas();
            }
        }
        finally { canvasBusy = false; }
    }

    private async Task DisposeCanvas()
    {
        var h = canvasHandle; canvasHandle = null;
        if (h is null) return;
        try { await h.InvokeVoidAsync("dispose"); } catch { }
        try { await h.DisposeAsync(); } catch { }
    }

    public async ValueTask DisposeAsync() => await DisposeCanvas();

}
