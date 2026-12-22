using PgmStudio.Contracts;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using PgmStudio.Client.Components;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Client.Features.Configure;

public partial class ConfigureTool : IDisposable
{
    // Empty on the slug-less /maps/new route (the Import phase, phase zero); set once a map exists — the
    // {Slug} route token is absent from /maps/new, so the parameter keeps its default there.
    [Parameter] public string Slug { get; set; } = "";
    private bool ImportMode => string.IsNullOrEmpty(Slug);

    private int phaseIndex;
    private int step;
    private int furthest;            // highest phase reached — gates the rail (later = locked)
    private string? mapName;
    private bool loaded;             // re-entry guard: the one-time load has been kicked off
    private bool ready;              // the load has COMPLETED — phase bodies read the intent, so gate them on this

    // The stored authoring intent (GET /map/{slug}/intent) is the source of truth for both gating and
    // persistence. Held as a mutable JsonObject so a phase body can patch its own slice and mark dirty;
    // the wizard re-PUTs the whole object on phase-advance (the save model, docs/tools/configure.md).
    private JsonObject? intent;
    private bool dirty;
    private int edits;               // every MarkDirty counts one, so a save clears dirty only for what it carried

    [Inject] private NavigationManager Nav { get; set; } = default!;

    // The intent is written with the revision it was read at (DocumentSave), so a tab holding an older intent is
    // refused rather than writing it back over someone else's save; and the wizard looks for such a save every
    // half-minute, so a person sees another's change without signing out and back in.
    private DocumentSave? document;
    private DocumentSave Document => document ??= new(Http);
    private string? saveMessage;     // why the last save did not land, in the studio's own words
    private bool changedElsewhere;   // the stored intent is newer than the one this tab read
    private readonly CancellationTokenSource closing = new();
    private CancellationTokenSource? pending;   // the autosave waiting out the last edit
    private static readonly TimeSpan AutosaveAfter = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan LookEvery = TimeSpan.FromSeconds(30);
    private SaveState save = SaveState.Saved;
    private enum SaveState { Saved, Saving, Unsaved }

    // The wizard phases for this map. Sketch-origin maps drop the Wools · Wool monuments step (wool monuments are
    // derived at export, not authored) and the World · Symmetry step (the sketch states it) — see LoadOriginAsync.
    private ConfigurePhase[] phases = ConfigurePhases.All;
    private bool fromSketch;
    /// <summary>The symmetry a sketch-origin map was drawn to, as the intent states one; null for none.</summary>
    private JsonObject? sketchSymmetry;

    private ConfigurePhase Phase => phases[phaseIndex];
    private int LastStep => Math.Max(0, Phase.Steps.Length - 1);
    private bool AtStart => phaseIndex == 0 && step == 0;
    private bool AtEnd => phaseIndex == phases.Length - 1 && step == LastStep;

    private bool BackEnabled => !AtStart;
    private string NextLabel => AtEnd ? "Export" : "Next";
    private string StepLabel => Phase.Steps.Length == 0 ? "Identity" : Phase.Steps[step];

    // A phase must be complete before its boundary Next persists the slice and unlocks the next phase
    // (docs/tools/configure.md, Phases). Step moves within a phase are always allowed; only crossing the
    // boundary is gated. Phases without a built body yet default to complete so the scaffold stays
    // browsable — each N-task swaps in its real predicate.
    private bool CanAdvance => Phase.Id switch
    {
        "info" => MetaValid(),   // Identity: needs a name + at least one author
        _ => true,
    };
    // At the very end (Review · XML step) Next is "Export", gated on the pre-flight export gate the
    // XML phase reports (the 409 from GET /xml); every other boundary is the per-phase completeness gate.
    private bool NextEnabled => step < LastStep || (AtEnd ? exportReady : CanAdvance);

    // Export wiring (Review · XML step). The XML phase fetches GET /xml and registers whether the
    // export gate is open + the download action; the editor-bar Export (Next at AtEnd) invokes it.
    private bool exportReady;
    private Func<Task>? exportAction;

    /// <summary>Whether the export download is in flight. The build behind it answers in about half a second
    /// on a 100×140 board — long enough for the control to sit inert with no sign the click landed, and short
    /// enough that a job and a poll would be the wrong machinery.</summary>
    private bool exporting;

    /// <summary>The XML step reports its export gate state + download action so the editor-bar Export
    /// (Next at the final step) can enable/run it.</summary>
    public void RegisterExport(bool ready, Func<Task>? download)
    {
        exportReady = ready;
        exportAction = download;
        StateHasChanged();
    }

    /// <summary>Clear the export registration when the XML step is left, so a stale action can't fire.</summary>
    public void ClearExport()
    {
        exportReady = false;
        exportAction = null;
    }

    // Topbar indicator — Saved · Saving… · Unsaved (no icons); blank until the intent has loaded.
    private string? SaveStatus => !loaded ? null : save switch
    {
        SaveState.Saving => "Saving…",
        SaveState.Unsaved => "Unsaved",
        _ => "Saved",
    };

    // A phase is "done" once its intent slice is present — the rail's green dot, and the prerequisite that
    // unlocks the next phase. Keyed by phase id, not by position: the objective phases are a variable-length
    // group, so an index would silently mean a different phase the moment one is added.
    //
    // The objective phases share ONE gate — the map carries at least one objective, of any kind. A map may be
    // CTW, DTM, DTC or any mix of them, so requiring a wool would block every map that has a core instead,
    // and requiring both would block every map that has one.
    private bool PhaseDone(ConfigurePhase phase) => phase.Id switch
    {
        "info" => MetaValid(),
        "world" => fromSketch || Obj("symmetry") is not null,
        "teams" => NonEmptyArray("teams"),
        "build" => Obj("build") is not null,
        _ when ConfigurePhases.IsObjective(phase.Id) => HasObjective(),
        // Every member of the match has a default, so a board that states none is a board that takes them.
        "match" => true,
        _ => false,
    };

    /// <summary>Whether the map states any objective at all — the shared gate behind every objective phase. A board
    /// whose kills pay is played for them, so it has one.</summary>
    private bool HasObjective() =>
        ConfigurePhases.ObjectiveSlices.Any(NonEmptyArray) || (intent?["killPoints"] is JsonValue kills && kills.TryGetValue(out int paid) && paid > 0);

    // Identity's slice is complete once it has a name and at least one (non-blank) author — the minimum
    // the generator needs (docs/tools/configure.md, Identity). Authors are {name, contribution?} objects.
    private bool MetaValid()
    {
        if (Obj("meta") is not { } m || string.IsNullOrWhiteSpace(Str(m, "name"))) return false;
        return m["authors"] is JsonArray a &&
               a.Any(n => n is JsonObject o && !string.IsNullOrWhiteSpace(Str(o, "name")));
    }

    // The unlocked range derives from the intent: every phase whose prerequisites (all earlier slices) are
    // present, plus the first not-yet-done phase to work on next.
    private int SliceFurthest()
    {
        var n = 0;
        while (n < phases.Length && PhaseDone(phases[n])) n++;
        return n;
    }

    protected override async Task OnParametersSetAsync()
    {
        if (ImportMode) return;   // Import phase (slug-less /maps/new) — nothing to load until a map exists
        if (loaded) return;   // Slug is a fixed route param — load identity + intent once
        loaded = true;
        await Task.WhenAll(LoadNameAsync(), LoadIntentAsync(), LoadOriginAsync());
        SeedMetaNameFromMap();   // a sketched/imported map's name lives on the row, not (yet) in the intent
        SeedSymmetryFromSketch();
        furthest = Math.Max(furthest, SliceFurthest());
        ready = true;            // only now may the phase bodies mount and read the loaded intent
    }

    // Prefill the meta name from the map's existing name (set at sketch-create / import) when the intent
    // has none yet, so a draft's name shows in Identity instead of a blank field. Not marked dirty: it's a
    // display prefill that persists on the first phase-advance like any other meta edit.
    private void SeedMetaNameFromMap()
    {
        if (string.IsNullOrWhiteSpace(mapName)) return;
        var meta = intent!["meta"] as JsonObject;
        if (meta is null) { meta = new JsonObject(); intent["meta"] = meta; }
        if (string.IsNullOrWhiteSpace(Str(meta, "name"))) meta["name"] = mapName;
    }

    // Sketch-origin maps auto-wire their monuments at export, and their sketch states the symmetry they were drawn
    // to, so the manual Wools · Wool monuments and World · Symmetry steps are dropped from the flow (best-effort: a
    // non-sketch / unreachable map keeps the full set).
    private async Task LoadOriginAsync()
    {
        try
        {
            var resp = await Http.GetAsync($"api/map/{Slug}/origin");
            if (resp.IsSuccessStatusCode)
            {
                var origin = await resp.Content.ReadFromJsonAsync<MapOriginDto>();
                if (origin?.Sketch == true)
                {
                    fromSketch = true;
                    phases = [.. ConfigurePhases.All.Select(p => p.Id switch
                    {
                        "wools" => p with { Steps = [.. p.Steps.Where(label => label != "Wool monuments")] },
                        "world" => p with { Steps = [.. p.Steps.Where(label => label != "Symmetry")] },
                        _ => p,
                    })];
                    sketchSymmetry = await LoadSketchSymmetryAsync();
                }
            }
        }
        catch { /* keep the default phases */ }
    }

    /// <summary>The symmetry the sketch's setup states, in the intent's shape; null where it states none.</summary>
    private async Task<JsonObject?> LoadSketchSymmetryAsync()
    {
        using var read = await Http.GetAsync($"api/map/{Slug}/sketch");
        if (!read.IsSuccessStatusCode) return null;
        var setup = (JsonNode.Parse(await read.Content.ReadAsStringAsync()) as JsonObject)?["setup"] as JsonObject;
        var mode = setup?["mirror_mode"]?.GetValue<string>();
        if (FoldModes.OfWord(mode) is null or FoldMode.None) return null;
        var center = setup!["center"] as JsonObject;
        return new JsonObject
        {
            ["mode"] = mode,
            ["centerX"] = center?["cx"]?.GetValue<double>() ?? 0,
            ["centerZ"] = center?["cz"]?.GetValue<double>() ?? 0,
        };
    }

    // A sketch-origin map takes the symmetry its sketch was drawn to, so the steps that turn a spawn or a wool about
    // the centre read it without asking. Not marked dirty: like the name, it is stored with the next save.
    private void SeedSymmetryFromSketch()
    {
        if (sketchSymmetry is null || intent is null || intent["symmetry"] is not null) return;
        intent["symmetry"] = sketchSymmetry;
    }

    private async Task LoadNameAsync()
    {
        // Best-effort: the shell renders regardless of whether the map has a DB row yet
        // (a freshly-imported/sketched world may not). The name is just for the breadcrumb.
        try
        {
            var resp = await Http.GetAsync($"api/map/{Slug}");
            if (resp.IsSuccessStatusCode)
            {
                mapName = (await resp.Content.ReadFromJsonAsync<MapDocumentDto>())?.Name;
            }
        }
        catch { /* shell is independent of map data */ }
    }

    private async Task LoadIntentAsync()
    {
        try
        {
            using var read = await Http.GetAsync($"api/map/{Slug}/intent");
            read.EnsureSuccessStatusCode();
            Document.Hold(read);
            intent = JsonNode.Parse(await read.Content.ReadAsStringAsync()) as JsonObject ?? new JsonObject();
        }
        catch { intent = new JsonObject(); Document.Forget(); }   // no row / not authored yet — start from empty intent
        _ = LookForOtherSavesAsync(closing.Token);
    }

    /// <summary>Every <see cref="LookEvery"/>, ask the studio which revision of the intent it holds, and say so
    /// when it is not the one this tab stands on: someone else saved the map.</summary>
    private async Task LookForOtherSavesAsync(CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                await Task.Delay(LookEvery, token);
                if (changedElsewhere || save == SaveState.Saving || Document.Held is not { } held) continue;
                using var read = await Http.GetAsync($"api/map/{Slug}/intent", token);
                if (read.IsSuccessStatusCode && read.Headers.ETag?.Tag is { } stored && stored != held
                    && save != SaveState.Saving && Document.Held == held)
                {
                    changedElsewhere = true;
                    await InvokeAsync(StateHasChanged);
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (HttpRequestException) { }
    }

    private void Reload() => Nav.NavigateTo(Nav.Uri, forceLoad: true);

    public void Dispose()
    {
        closing.Cancel();
        pending?.Cancel();
    }

    /// <summary>The working intent a phase body edits; call <see cref="MarkDirty"/> after mutating it so
    /// the slice persists on the next phase-advance.</summary>
    public JsonObject Intent => intent ??= new JsonObject();

    // Re-render on every edit, not just the Saved→Unsaved transition: a phase body's completeness can
    // change with any keystroke (e.g. the first author appearing), and Next's enabled state is derived
    // from it, so the wizard must re-evaluate each time.
    public void MarkDirty()
    {
        dirty = true;
        edits++;
        save = SaveState.Unsaved;
        StateHasChanged();
        pending?.Cancel();
        pending = CancellationTokenSource.CreateLinkedTokenSource(closing.Token);
        _ = AutosaveAsync(pending.Token);
    }

    /// <summary>Save once the author has stopped editing for <see cref="AutosaveAfter"/>.</summary>
    private async Task AutosaveAsync(CancellationToken token)
    {
        try { await Task.Delay(AutosaveAfter, token); }
        catch (OperationCanceledException) { return; }
        await InvokeAsync(SaveIfDirtyAsync);
    }

    /// <summary>Run an action that persists immediately (a phase body whose edit saves on the spot, e.g.
    /// island exclude/include — not the deferred intent PUT), reflecting it in the topbar as Saving… → Saved.
    /// Never marks the intent dirty: there's nothing pending. Returns false if the action failed.</summary>
    public async Task<bool> TrackInstantSaveAsync(Func<Task> action)
    {
        save = SaveState.Saving; StateHasChanged();
        try { await action(); save = SaveState.Saved; StateHasChanged(); return true; }
        catch { save = SaveState.Unsaved; StateHasChanged(); return false; }
    }

    // Persist the whole intent (one idempotent regenerate, §3) when a dirty phase is left; a clean phase
    // is a no-op so we don't regenerate for nothing. After saving, a fresh slice may unlock the next phase.
    private async Task SaveIfDirtyAsync()
    {
        if (!dirty || intent is null) return;
        save = SaveState.Saving; StateHasChanged();
        var carried = edits;
        var outcome = await Document.PutAsync($"api/map/{Slug}/intent", () =>
        {
            carried = edits;   // what the body holds is the intent as it stands when the turn comes
            return Task.FromResult<HttpContent>(new StringContent(intent.ToJsonString(), Encoding.UTF8, "application/json"));
        });
        if (outcome.Landed)
        {
            if (edits == carried) dirty = false;
            save = dirty ? SaveState.Unsaved : SaveState.Saved;
            saveMessage = Remarked(outcome.Raised);
        }
        else if (outcome.Status == PgmStudio.Client.Components.SaveStatus.Refused)
        {
            save = SaveState.Unsaved;
            saveMessage = outcome.Message;
            changedElsewhere |= Document.Superseded;
        }
        furthest = Math.Max(furthest, SliceFurthest());
        StateHasChanged();
    }

    /// <summary>What a landed save was told besides that it landed — a field the studio kept nowhere among it —
    /// in the studio's own sentences, or null where it was told nothing.</summary>
    private static string? Remarked(IReadOnlyList<Finding> raised) => raised.Count switch
    {
        0 => null,
        1 => $"Saved, with a warning: {raised[0].Message}",
        _ => $"Saved, with {raised.Count} warnings: {string.Join(" · ", raised.Take(2).Select(finding => finding.Message))}"
             + (raised.Count > 2 ? $" · and {raised.Count - 2} more" : ""),
    };

    /// <summary>The furthest phase the rail opens. The objective phases are a group rather than a sequence, so
    /// reaching one reaches every one of them: a flag-only map is not walked through three empty objective phases
    /// to its flags.</summary>
    private int Reach
    {
        get
        {
            var reach = furthest;
            while (reach + 1 < phases.Length && reach >= 0 && ConfigurePhases.IsObjective(phases[reach].Id)
                   && ConfigurePhases.IsObjective(phases[reach + 1].Id))
                reach++;
            return reach;
        }
    }

    private async Task JumpPhase(string id)
    {
        // Index into THIS map's phase list, not the catalog — they are the same length today and need not be.
        var i = Array.FindIndex(phases, p => p.Id == id);
        if (i < 0 || i > Reach || i == phaseIndex) return;   // locked / no-op
        await SaveIfDirtyAsync();   // leaving the current phase
        phaseIndex = i;
        step = 0;
    }

    private async Task JumpStep(int j)
    {
        if (j < 0 || j > LastStep || j == step) return;
        await SaveIfDirtyAsync();   // a step is as far as an edit waits to reach the studio
        step = j;
    }

    private async Task Back()
    {
        if (step > 0) { await SaveIfDirtyAsync(); step--; return; }
        if (phaseIndex > 0)
        {
            await SaveIfDirtyAsync();   // crossing a phase boundary
            phaseIndex--;
            step = LastStep;
        }
    }

    private async Task Next()
    {
        if (step < LastStep) { await SaveIfDirtyAsync(); step++; return; }
        if (phaseIndex < phases.Length - 1)
        {
            await SaveIfDirtyAsync();   // crossing a phase boundary persists the slice; that unlocks the next phase
            phaseIndex++;
            step = 0;
            return;
        }
        // AtEnd — the Review · XML step: Next is Export. NextEnabled already gated it on the open
        // export gate, so reaching here means the XML phase registered a download action; run it.
        if (exportAction is null) return;
        exporting = true;
        StateHasChanged();   // the busy label has to reach the DOM before the await, not after it
        try { await exportAction(); }
        finally { exporting = false; }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
        => await JS.InvokeVoidAsync("studio.icons");

    // ── intent slice helpers (presence checks over the camelCase intent JSON) ──
    private JsonObject? Obj(string key) => intent?[key] as JsonObject;
    private bool NonEmptyArray(string key) => intent?[key] is JsonArray a && a.Count > 0;
    private static string Str(JsonObject o, string key) => o[key] is JsonValue v && v.TryGetValue(out string? s) ? s ?? "" : "";
}
