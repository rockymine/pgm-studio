using System.Text.Json.Nodes;
using PgmStudio.Contracts;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using PgmStudio.Client.Components;
using PgmStudio.Vocabulary;

namespace PgmStudio.Client.Features.Sketch;

public partial class SketchTool
{
    [Parameter] public string Slug { get; set; } = "";

    [Inject] private StudioAccess Access { get; set; } = default!;

    private ElementReference svgRef, wrapRef;
    /// <summary>The floating top-left readout. Its three elements are handed to the canvas on mount, which
    /// then writes cursor / size / zoom into them directly — per mousemove, far too often to render.</summary>
    private CanvasReadout? readout;
    private IJSObjectReference? handle;
    private DotNetObjectReference<SketchTool>? selfRef;

    private string tool = "move";
    private string op = "add";
    private string mode = SymmetryModes.None;
    private double centreX = 0;
    private double centreZ = 0;
    private bool mirrorOn = true;
    private bool shapesOn = false;
    private bool chunksOn = true;
    private bool blocksOn = false;   // the rasterized block-footprint preview
    private bool reliefOn = false;   // the height contours of the built ground
    private bool snapOn = true;
    private IsoView iso = default!;
    private string? mapName;
    private bool canUndo, canRedo;
    /// <summary>The theme in hand while the Apply step is up. The canvas paints it on a click and can lift
    /// another into it, so the tool holds it and the rail reads it.</summary>
    private string themeBrush = "";

    // ── Phases (rail): Info (Identity + Settings steps) · Draw (the canvas). Draw stays mounted while
    //    Info is up (hidden, not torn down) so the drawing state + zoom survive the trip. ──
    [SupplyParameterFromQuery] public string? Phase { get; set; }

    /// <summary>A note to open, which opens Review's Notes step on its thread — the link a ruling written into
    /// the gameplay law carries back to where it was decided.</summary>
    [SupplyParameterFromQuery] public long? Note { get; set; }

    /// <summary>The linked note while it waits to be opened. It is opened once: the link then leaves the address,
    /// so coming back to Review shows what the author was reading rather than the link's thread.</summary>
    private long? linkedNote;

    private void LinkOpened()
    {
        linkedNote = null;
        Nav.NavigateTo(Nav.GetUriWithQueryParameter("note", (long?)null), replace: true);
    }
    private string active = "draw";
    private bool InfoActive => active == "info";
    private bool DrawActive => active == "draw";
    private Task GoInfo() { infoStep = 0; return SetPhase("info"); }
    private Task GoDraw() => SetPhase("draw");

    // ── Theme phase: the map's whole finish, in one step on the live canvas. A theme is taken in hand from the
    //    strip and put on a shape by clicking it; the inspector shows what is in hand, what the selection
    //    carries, and — with nothing selected — what the board falls back to, the room shells among it.
    //    Authoring a theme is the library's, so the phase picks and places rather than defining. ──
    private bool ThemeActive => active == "theme";
    private async Task GoTheme() { await SetPhase("theme"); await SetTool("select"); }

    /// <summary>The board's finish as the bridge last announced it, handed whole to the strip and the
    /// inspector so the two views of one registry cannot disagree about it.</summary>
    private SketchThemes themes = SketchThemes.Empty;

    /// <summary>Whether the inspector is showing the add-from-library panel; the strip's + toggles it.</summary>
    private bool themeAddOpen;

    /// <summary>Step the theme in hand through the registry, empty hand included — so one pair of keys reaches
    /// every theme however many there are, and putting one down is a step like any other. Answers only in the
    /// phase that hands a brush out: a brush armed anywhere else would make a click paint where it selects.</summary>
    private Task CycleTheme(int by)
    {
        if (!ThemeActive || themes.Ids.Count == 0) return Task.CompletedTask;
        var ring = themes.Ids.Count + 1;                     // the registry, plus the empty hand
        var at = themeBrush.Length == 0 ? 0 : themes.Ids.ToList().IndexOf(themeBrush) + 1;
        var next = ((at + by) % ring + ring) % ring;
        return SetThemeBrush(next == 0 ? "" : themes.Ids[next - 1]);
    }

    // ── Dressing phase ──
    // One step, not two. Dressing has nothing to define up front: every part of it is a thing put somewhere,
    // so the phase is the canvas with its own placing tools and an inspector for whatever is under the cursor.
    // The Theme phase keeps its create/apply split because a theme genuinely is a recipe authored once.
    private bool DressingActive => active == "dressing";
    private string dressingJson = "";
    private async Task GoDressing() { await SetPhase("dressing"); await SetTool("select"); }

    // ── Review phase (docs/tools/sketch.md): the board as a player sees it ──
    // Two steps over the board as stored — so entering it saves first. Cameras is the canvas, with the eye tool
    // armed and the camera in hand in the inspector; Notes is a gallery of pictures drawn with the game's own
    // textures, with the threads beside it. The views and the notes are each held once, by the objects below,
    // and shared by every body that shows them.
    private SketchViews views = default!;
    private SketchNotes notes = default!;
    private bool ReviewActive => active == "review";
    private bool CamerasActive => ReviewActive && views.Placing;
    private bool NotesActive => ReviewActive && !views.Placing;

    private static readonly string[] ReviewSteps = ["Cameras", "Notes"];

    // ── The editor bar's phase: what each phase is called, which of its steps is up, and where Back and Next go.
    private int infoStep;

    /// <summary>The open phase as the bar and the rail show it. <paramref name="Moves"/> is false where Back and
    /// Next have nothing to move between (History), and <paramref name="Finishes"/> true where Next is the finish
    /// that builds the world and opens Configure (Review's last step).</summary>
    private sealed record BarPhase(string Title, IReadOnlyList<string> Steps, int Step, string NextLabel,
                                   Func<Task> OnBack, Func<Task> OnNext, Func<int, Task> OnStep,
                                   bool Moves = true, bool Finishes = false);

    private static readonly Func<int, Task> NoStep = _ => Task.CompletedTask;

    /// <summary>Next names where it goes: the step after this one, or the phase after the last step.</summary>
    private static string NextTo(string where) => $"Next: {where}";

    private BarPhase BarMove
    {
        get
        {
            if (InfoActive)
            {
                var last = SketchInfoPhase.Steps.Count - 1;
                return new("Identity", SketchInfoPhase.Steps, infoStep,
                    NextTo(infoStep == last ? "Draw" : SketchInfoPhase.Steps[infoStep + 1]),
                    () => { infoStep = 0; return Task.CompletedTask; },
                    () => { if (infoStep < last) { infoStep++; return Task.CompletedTask; } return OpenDraw(); },
                    step => { infoStep = step; return Task.CompletedTask; });
            }
            if (ThemeActive) return new("Theme", [], 0, NextTo("Decoration"), GoRelief, GoDressing, NoStep);
            if (DressingActive) return new("Decoration", [], 0, NextTo("Review"), GoTheme, GoReview, NoStep);
            if (ReliefActive) return new("Terraform", [], 0, NextTo("Theme"), GoDraw, GoTheme, NoStep);
            if (HistoryActive) return new("History", [], 0, "Next", GoReview, GoDraw, NoStep, Moves: false);
            if (CamerasActive) return new("Review", ReviewSteps, 0, NextTo(ReviewSteps[1]), GoDressing, ShowNotes, StepReview);
            if (NotesActive) return new("Review", ReviewSteps, 1, FinishLabel, ShowCameras, FinishAsync, StepReview, Finishes: true);
            // A step's index is into the names this render draws, so the offset that maps it back is the one they
            // were drawn with: the Places step can arrive between a render and the click on it.
            var first = FirstDrawStep;
            return new("Draw", DrawStepNames, drawStep - first,
                NextTo(drawStep == LayoutStep ? "Terraform" : DrawStepNames[drawStep - first + 1]),
                drawStep == first ? GoInfo : () => StepDraw(drawStep - 1),
                drawStep == LayoutStep ? GoRelief : () => StepDraw(drawStep + 1), step => StepDraw(step + first));
        }
    }

    private const string DownloadTitle = "Download map";
    private const string FinishLabel = "Build & open Configure";

    private Task StepReview(int step) => step == 0 ? ShowCameras() : ShowNotes();

    /// <summary>Open a thread from History: Review's Notes, on that thread.</summary>
    private async Task OpenNoteFromHistory(long id)
    {
        linkedNote = id;
        await GoReview();
        await ShowNotes();
    }

    /// <summary>How often Review reads the board's changes again while it is up, so a drive landing behind it
    /// moves the threads' counts and asks for the pictures to be drawn again.</summary>
    private static readonly TimeSpan FollowEvery = TimeSpan.FromSeconds(30);
    private CancellationTokenSource? following;

    /// <summary>Read the board's changes every <see cref="FollowEvery"/> until Review is left.</summary>
    private async Task FollowBoardAsync()
    {
        following?.Cancel();
        var stop = (following = new CancellationTokenSource()).Token;
        using var timer = new PeriodicTimer(FollowEvery);
        try
        {
            while (await timer.WaitForNextTickAsync(stop) && ReviewActive) await InvokeAsync(FollowOnceAsync);
        }
        catch (OperationCanceledException) { }
    }

    /// <summary>The tab came back into view: the board may have moved while it was away.</summary>
    [JSInvokable]
    public async Task TabShown()
    {
        if (ReviewActive) await FollowOnceAsync();
    }

    private async Task FollowOnceAsync()
    {
        await history.LoadChangesAsync();
        await notes.LoadAsync();
    }

    /// <summary>Draw Review's pictures again over the board as it is stored now. The views are asked for before
    /// the round moves, so the build queue answers them ahead of the pictures the new round asks for.</summary>
    private async Task RedrawReview()
    {
        await views.LoadAsync(clear: false);
        views.NextRound();
        await history.LoadChangesAsync();
        await notes.LoadAsync();
    }

    /// <summary>Enter Review on its first step, Cameras. Placing starts before the phase changes, so the phase is
    /// never drawn on its Notes step on the way in.</summary>
    private async Task GoReview()
    {
        tool = "select";
        saveCts?.Cancel();
        await SaveAsync(CancellationToken.None);
        views.NextRound();
        await iso.LeaveAsync();
        await views.BeginPlacingAsync();
        await SetPhase("review");
        await SetTool("eye");
        var readingNotes = notes.LoadAsync();
        await views.LoadAsync();
        await history.LoadChangesAsync();
        await readingNotes;
        _ = FollowBoardAsync();
    }

    // ── History: the board's changes, what each did drawn on the canvas, and putting it back ──
    private bool HistoryActive => active == "history";
    private SketchHistory history = default!;

    /// <summary>Stores what the canvas holds ahead of a restore. Answers the sentence the restore is refused
    /// with where this tab is out of date, and null where the board is stored.</summary>
    private async Task<string?> SaveBeforeRestoreAsync()
    {
        saveCts?.Cancel();
        await SaveAsync(CancellationToken.None);
        return Document.Superseded ? "This tab is out of date. Reload the page before restoring." : null;
    }

    private async Task GoHistory()
    {
        tool = "select";
        saveCts?.Cancel();
        await SaveAsync(CancellationToken.None);
        await SetPhase("history");
        await history.LoadChangesAsync();
        await notes.LoadAsync();
        await history.OpenAsync();
    }

    /// <summary>Open History on what changed after a thread's last message.</summary>
    private async Task ShowChangesSince(long from)
    {
        await GoHistory();
        await history.ShowSpan(from, history.LatestChange);
    }

    /// <summary>Review's Cameras step: the canvas, with the eye tool in hand.</summary>
    private async Task ShowCameras()
    {
        await iso.LeaveAsync();
        await views.BeginPlacingAsync();
        await SetTool("eye");
        await PushPlacesAsync();
    }

    /// <summary>Review's Notes step: the pictures, and the threads beside them.</summary>
    private async Task ShowNotes()
    {
        await views.EndPlacingAsync();
        await SetTool("select");
        await PushPlacesAsync();
    }

    /// <summary>The board could not be built for the Board layer.</summary>
    [JSInvokable]
    public void OnBoardUnavailable(string reason) => views.BoardUnavailable(reason);

    /// <summary>The canvas's eye tool was released: a stand point and what it looks at, or only the latter —
    /// for a new view, or for the camera <paramref name="id"/> names, picked up and moved.</summary>
    [JSInvokable]
    public void OnViewPicked(int? fromX, int? fromZ, int lookX, int lookZ, string? id) =>
        views.Picked(fromX, fromZ, lookX, lookZ, id);

    /// <summary>Store the camera in the inspector and list it, with the next camera still to place.</summary>
    private async Task KeepView(MapViewKeepRequest request)
    {
        if (!await views.KeepAsync(request)) return;
        await views.DiscardAsync();
        await views.LoadAsync(clear: false);
    }

    // ── Terraform phase (docs/tools/sketch.md, Terraform) ──
    // One step, like Dressing and for the same reason: every modifier is a thing traced somewhere, so the phase
    // is the canvas with its own tools and an inspector for the modifier picked. It sits between Draw and Theme
    // because the stack is geometry — it changes what the rasterizer emits — so it has to precede the two
    // passes that read the built surface.
    private bool ReliefActive => active == "relief";
    private async Task GoRelief() { openFlyout = null; await SetPhase("relief"); await SetTool("select"); }

    /// <summary>Whether the canvas is being used to place a scope rather than to draw — today only Theme,
    /// which selects shapes it does not edit.</summary>
    private bool ScopeApplyActive => ThemeActive;

    /// <summary>The tools that make a shape, and so the only ones the operation decides anything for. Measure
    /// reads, split cuts what is already there, and move/select do not draw at all — with one of those armed
    /// the operation is set but idle, which is what the pill dims to say.</summary>
    private static readonly string[] DrawTools = ["rectangle", "polygon", "polyline", "lasso"];

    private bool DrawToolActive => DrawTools.Contains(tool);

    private bool Carving => op == "subtract";

    // The button already prints the mode it is in, so its tooltip has only the other half to give: what the
    // click does. Naming the destination and not the state keeps it to two words.
    private string OpTitle => Carving ? "Switch to build" : "Switch to carve";

    private Task ToggleOperation() => SetOperation(Carving ? "add" : "subtract");

    /// <summary>The colour the draw group wears — the same fill the canvas gives a shape of that operation,
    /// so the palette states what the drawing will look like. The group fades itself (DockGroup.Idle) when
    /// the armed tool draws nothing; the colour is the mode either way.</summary>
    private string OpAccent => Carving ? "var(--canvas-sub-fill)" : "var(--canvas-add-fill)";

    // Each overlay toggle is named once, so its chip and its line in the keyboard sheet read the same. The blocks
    // chip shows the bare voxelization while drawing and the paint on top of it in Palette.
    private const string ChipShapesTitle = "Show the drawn shapes";
    private const string ChipMirrorTitle = "Show the symmetry copies";
    private const string ChipChunksTitle = "Show the chunk grid";
    private const string ChipBlocksTitle = "Show the built blocks";
    private const string ChipContoursTitle = "Show the height contours";
    private const string SnapTitle = "Snap to shape edges";

    // The shapes the current selection themes: a group's members, else the single selected shape, else none.
    private IReadOnlyList<string> ScopeTargetShapeIds =>
        selectedGroupId is not null ? (SelectedGroup?.ShapeIds ?? (IReadOnlyList<string>)[])
        : selectedShapeId is not null ? new[] { selectedShapeId }
        : [];

    // A freshly-created sketch lands on Identity (?phase=identity) to name it; opening an existing one goes
    // straight to Draw, or to the phase and step its address names (SketchTool.Address.cs).
    protected override void OnInitialized()
    {
        iso = new IsoView(() => handle, StateHasChanged);
        history = new SketchHistory(Http, Slug, json => Bridge("setDiff", json), SaveBeforeRestoreAsync, ReloadLayoutAsync);
        views = new SketchViews(Http, Slug, json => Bridge("setViews", json), json => Bridge("setViewDraft", json),
                                shown => Bridge("setBoardView", shown));
        notes = new SketchNotes(Http, Access, Slug);
        history.Changed += StateHasChanged;
        views.Changed += StateHasChanged;
        notes.Changed += StateHasChanged;
        if (Phase == PhaseWords["info"]) active = "info";
    }

    /// <summary>Call a bridge verb, or nothing before the canvas is mounted.</summary>
    private Task Bridge(string verb, params object?[] args) =>
        handle?.InvokeVoidAsync(verb, args).AsTask() ?? Task.CompletedTask;

    // Switching phases only flips which body renders: the canvas observes its own wrap and re-measures
    // (and runs a deferred fit) when Draw un-hides. Nudging it from here would run against the still-
    // hidden DOM — this method returns before the phase div is re-rendered.
    private async Task SetPhase(string p)
    {
        active = p;
        await PushCanvasMode(p);
    }

    // What the canvas is in a given phase, pushed from the one place a phase changes so no route in or out can
    // leave the wrong mode behind. Editing geometry belongs to Draw alone, so every other phase gets the canvas
    // as a selection surface; and only Theme previews the finished paint, because while the shapes are still
    // being drawn the Blocks overlay should show the voxelization it is there to show, not a finishing pass.
    private async Task PushCanvasMode(string phase)
    {
        if (handle is null) return;
        // Undo and Redo walk the steps of the phase in view and no other's.
        await handle.InvokeVoidAsync("setPhase", phase);
        await handle.InvokeVoidAsync("setSelectOnly", phase is "theme" or "relief" or "dressing" or "review" or "history");
        // What a change did is drawn only while History is up.
        if (phase != "history") await handle.InvokeVoidAsync("setDiff", (string?)null);
        // Both finishing phases show the paint: Theme is authoring it, and Dressing is placing things on it,
        // which is a judgement about the finish as much as about the planting.
        await handle.InvokeVoidAsync("setPaintPreview", phase is "theme" or "dressing" or "review");
        await handle.InvokeVoidAsync("setDressingMode", phase == "dressing");
        // Entering Terraform turns the contour overlay on with it: the phase shows the stack and the ground it
        // made at once, which is the only way a modifier can be tuned by eye. Leaving does not switch the chip
        // off — it is the author's, and Draw shows the contours again — but a phase without the chip does not
        // draw them (PushPhaseOverlays).
        await handle.InvokeVoidAsync("setReliefMode", phase == "relief");
        // What a plain click picks. A group is the unit in Draw, where a landmass is what moves. In Theme the
        // job is naming one shape, so a click picks the shape and the group is reached with Alt or from the tree.
        await handle.InvokeVoidAsync("setPickUnit", phase == "theme" ? "shape" : "group");
        // A brush and the panel that fills it only exist while the phase that hands one out is up.
        if (phase != "theme") { themeAddOpen = false; await SetThemeBrush(""); }
        if (phase == "relief") reliefOn = true;
        // The kept views and the one being placed are drawn only while the phase that places them is up.
        if (phase != "review") await views.ClearCanvasAsync();
        await PushPhaseOverlays(phase);
        await PushLayoutEditingAsync();
        await PushPlacesAsync();
    }

    // ── the overlays a phase offers, and which of them it turns on as it is entered ──
    // A phase shows the layer it works on and the layer it works against. An overlay that would draw a fact
    // another shown layer already carries is not offered at all: the contour layer is the height without the
    // blocks, so wherever the blocks are shown it states the same thing twice. Snap is not among these — it
    // modifies a drag rather than showing anything, so it sits in the dock beside the tools that drag.
    private const string ChipShapes = "shapes";
    private const string ChipMirror = "mirror";
    private const string ChipChunks = "chunks";
    private const string ChipBlocks = "blocks";
    private const string ChipRelief = "relief";

    /// <summary>What a phase puts in the overlay bar, and which of those it switches on as it is entered.</summary>
    private sealed record PhaseOverlay(string[] Offered, string[] On);

    private static readonly Dictionary<string, PhaseOverlay> Overlays = new()
    {
        ["info"]     = new([ChipShapes, ChipMirror, ChipChunks, ChipBlocks], []),
        // Contours are offered while drawing, off until asked for: ground shaped by anchor heights, a height mode
        // or a stacked layer is drawn on them, and that is what an author needs to see while placing a shape.
        ["draw"]     = new([ChipShapes, ChipMirror, ChipChunks, ChipBlocks, ChipRelief], []),
        // The contour layer comes on with the phase's canvas mode, so it is offered here but not pushed again.
        ["relief"]   = new([ChipRelief, ChipShapes, ChipMirror, ChipChunks, ChipBlocks], [ChipShapes]),
        ["theme"]    = new([ChipBlocks, ChipShapes, ChipMirror, ChipChunks], [ChipBlocks, ChipShapes]),
        ["dressing"] = new([ChipBlocks, ChipShapes, ChipMirror, ChipChunks], [ChipBlocks, ChipShapes]),
        // Placing a view draws the Board layer and the views, and nothing else, whatever the other chips say;
        // leaving gives them back as the author had them. The shaded board carries the height, so no chip is
        // offered over it.
        ["review"]   = new([], []),
        // A change is drawn as outlines over the board, and the shapes it did not touch are what those are read
        // against, so the shapes come on with it.
        ["history"]  = new([ChipShapes, ChipMirror, ChipChunks, ChipBlocks], [ChipShapes]),
    };

    private static PhaseOverlay OverlaysOf(string phase) => Overlays.GetValueOrDefault(phase, Overlays["draw"]);

    /// <summary>Whether this phase puts a chip in the overlay bar at all.</summary>
    private bool ChipOffered(string chip) => OverlaysOf(active).Offered.Contains(chip);

    /// <summary>Switch on what the phase being entered works on. What it does not name is left as the author
    /// had it: a chip they switched by hand answers a question they asked, and arriving in a phase is not a
    /// reason to forget the answer.</summary>
    private async Task PushPhaseOverlays(string phase)
    {
        if (handle is null) return;
        var on = OverlaysOf(phase).On;
        if (on.Contains(ChipShapes) && !shapesOn) { shapesOn = true; await handle.InvokeVoidAsync("setShapesVisible", true); }
        if (on.Contains(ChipBlocks) && !blocksOn) { blocksOn = true; await handle.InvokeVoidAsync("setBlocksVisible", true); }
        // A phase that does not offer the contours does not draw them: the chip is not there to turn them off,
        // and the blocks it shows carry the height already. The author's setting waits for the next phase that
        // offers the chip.
        await handle.InvokeVoidAsync("setReliefVisible", reliefOn && OverlaysOf(phase).Offered.Contains(ChipRelief));
    }

    // Layout pushed from the bridge (OnLayout) + the current selection (OnShapeSelected/OnGroupSelected).
    private List<SketchGroupRow> groups = [];
    private List<SketchShapeRow> shapes = [];
    private List<SketchLayerRow> layerRows = [];
    private string? activeLayerId;
    private string? selectedShapeId;
    private string? selectedGroupId;
    private int selectedVertexIdx = -1;
    private double selectedVertexHeight;
    private List<SketchSlopeControl> slopeControls = [];   // shift-marked surface-slope controls (2–3)
    // The plan piece a click picked. Not one of `shapes` — the bridge keeps the plan's own pieces apart from
    // the shapes an author drew — so the row itself is held rather than an id into a list.
    private SketchStructuralRow? selectedStructural;
    private List<SketchStructuralRow> pieceRows = [];
    // Why the last drag on a plan piece was not made. The intent owns where a room is, so a move is asked
    // rather than told, and a refusal is the answer rather than a fault.
    private string? structuralNote;
    // Why the last point removal was not made — shown in the overlay bar until the bridge clears it.
    private string? editNote;

    private SketchShapeRow? SelectedShape => shapes.FirstOrDefault(s => s.Id == selectedShapeId);
    private SketchGroupRow? SelectedGroup => groups.FirstOrDefault(i => i.Id == selectedGroupId);

    private Task Undo() => handle?.InvokeVoidAsync("undo").AsTask() ?? Task.CompletedTask;
    private Task Redo() => handle?.InvokeVoidAsync("redo").AsTask() ?? Task.CompletedTask;

    /// <summary>The brush the canvas lifted, or the one it was handed back.</summary>
    [JSInvokable]
    public void OnThemeBrush(string id)
    {
        themeBrush = id ?? "";
        StateHasChanged();
    }

    /// <summary>Take a theme in hand from the strip, or put down the one already held by taking it again.</summary>
    private Task TakeTheme(string id) => SetThemeBrush(id == themeBrush ? "" : id);

    private async Task SetThemeBrush(string id)
    {
        themeBrush = id ?? "";
        if (handle is not null) await handle.InvokeVoidAsync("setThemeBrush", themeBrush);
        StateHasChanged();
    }

    /// <summary>What the open phase's undo stack can do now, so the tool can say so.</summary>
    [JSInvokable]
    public void OnHistory(bool undo, bool redo)
    {
        (canUndo, canRedo) = (undo, redo);
        StateHasChanged();
    }

    /// <summary>A chord this tool registered. The registry holds the label and the group; this holds what the
    /// chord does, so the two halves of a binding sit in the one language each is written in.</summary>
    [JSInvokable]
    public async Task OnShortcut(string id)
    {
        switch (id)
        {
            case "sketch.phase.info": await GoInfo(); break;
            case "sketch.phase.draw": await GoDraw(); break;
            case "sketch.phase.relief": await GoRelief(); break;
            case "sketch.phase.theme": await GoTheme(); break;
            case "sketch.phase.dressing": await GoDressing(); break;
            case "sketch.phase.review": await GoReview(); break;
            case "sketch.phase.history": await GoHistory(); break;
            case "sketch.tool.select": await SetTool("select"); break;
            case "sketch.tool.move": await SetTool("move"); break;
            case "sketch.tool.rectangle": await SetTool("rectangle"); break;
            case "sketch.tool.polygon": await SetTool("polygon"); break;
            case "sketch.tool.polyline": await SetTool("polyline"); break;
            case "sketch.tool.lasso": await SetTool("lasso"); break;
            case "sketch.tool.measure": await SetTool("measure"); break;
            case "sketch.tool.split": await SetTool("split"); break;
            case "sketch.op": await ToggleOperation(); break;
            case "sketch.fit": await OnFit(); break;
            case "sketch.chip.shapes": await ToggleShapes(); break;
            case "sketch.chip.mirror": await ToggleMirror(); break;
            case "sketch.chip.chunks": await ToggleChunks(); break;
            case "sketch.chip.blocks": await ToggleBlocks(); break;
            case "sketch.chip.relief": await ToggleRelief(); break;
            case "sketch.chip.snap": await ToggleSnap(); break;
            case "sketch.theme.next": await CycleTheme(1); break;
            case "sketch.theme.prev": await CycleTheme(-1); break;

            case "sketch.save":
                saveCts?.Cancel();
                await SaveAsync(CancellationToken.None);
                break;
        }
        StateHasChanged();
    }

    /// <summary>Every chord this tool answers. `label` and `group` are what the `?` sheet and the command
    /// palette render, and the registry refuses an entry without them.</summary>
    private static readonly object[] Shortcuts =
    [
        new { id = "sketch.phase.info",      keys = "1", label = "Go to Identity", group = "Phases" },
        new { id = "sketch.phase.draw",      keys = "2", label = "Go to Draw",     group = "Phases" },
        new { id = "sketch.phase.relief",    keys = "3", label = "Go to Terraform", group = "Phases" },
        new { id = "sketch.phase.theme",     keys = "4", label = "Go to Theme",  group = "Phases" },
        new { id = "sketch.phase.dressing",  keys = "5", label = "Go to Decoration", group = "Phases" },
        new { id = "sketch.phase.review",    keys = "6", label = "Go to Review",   group = "Phases" },
        new { id = "sketch.phase.history",   keys = "7", label = "Go to History",  group = "Phases" },
        new { id = "sketch.tool.select",     keys = "v", label = "Select",  group = "Tools" },
        new { id = "sketch.tool.move",       keys = "h", label = "Pan",     group = "Tools" },
        new { id = "sketch.tool.rectangle",  keys = "r", label = "Rectangle", group = "Tools" },
        new { id = "sketch.tool.polygon",    keys = "p", label = "Polygon", group = "Tools" },
        new { id = "sketch.tool.polyline",   keys = "w", label = "Polyline", group = "Tools" },
        new { id = "sketch.tool.lasso",      keys = "l", label = "Lasso",   group = "Tools" },
        new { id = "sketch.tool.measure",    keys = "m", label = "Measure", group = "Tools" },
        new { id = "sketch.tool.split",      keys = "x", label = "Split",   group = "Tools" },
        new { id = "sketch.op",              keys = "b", label = "Switch between build and carve", group = "Tools" },
        new { id = "sketch.fit",             keys = "f", label = "Zoom to fit", group = "Canvas" },
        new { id = "sketch.chip.shapes",     keys = "alt+1", label = ChipShapesTitle, group = "Overlays" },
        new { id = "sketch.chip.mirror",     keys = "alt+2", label = ChipMirrorTitle, group = "Overlays" },
        new { id = "sketch.chip.chunks",     keys = "alt+3", label = ChipChunksTitle, group = "Overlays" },
        new { id = "sketch.chip.blocks",     keys = "alt+4", label = ChipBlocksTitle, group = "Overlays" },
        new { id = "sketch.chip.relief",     keys = "alt+5", label = ChipContoursTitle, group = "Overlays" },
        new { id = "sketch.chip.snap",       keys = "alt+6", label = SnapTitle, group = "Tools" },
        new { id = "sketch.theme.next",      keys = "]", label = "Next theme",     group = "Theme" },
        new { id = "sketch.theme.prev",      keys = "[", label = "Previous theme", group = "Theme" },
        new { id = "sketch.save",            keys = "mod+s", label = "Save", group = "Everywhere", inField = true },
    ];

    /// <summary>Whether the caller may not write this map, as the shell answers it (a <see cref="WriteGate"/>
    /// in the body hands it over, since the shell's cascade never reaches the tool that renders the shell).
    /// Closed until the answer is in: the canvas changes nothing, and nothing is saved or discarded.</summary>
    private bool writeClosed = true;

    private async Task OnWriteReason(string? reason)
    {
        writeClosed = reason is not null;
        if (handle is not null) await handle.InvokeVoidAsync("setReadOnly", writeClosed);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await JS.InvokeVoidAsync("studio.icons");
        if (!firstRender)
        {
            WriteAddress();
            return;
        }
        selfRef = DotNetObjectReference.Create(this);
        handle = await JS.InvokeAsync<IJSObjectReference>(
            "studio.mountSketch", svgRef, wrapRef, readout!.Cursor, readout.Zoom, readout.Size, selfRef, Slug);
        await handle.InvokeVoidAsync("setReadOnly", writeClosed);
        await ReloadLayoutAsync();
        await LoadNameAsync();
        await LoadPlacesAsync();
        await JS.InvokeVoidAsync("studio.watchTabShown", KeyOwner, selfRef, nameof(TabShown));
        await JS.InvokeVoidAsync("studio.registerKeys", KeyOwner, selfRef,
            System.Text.Json.JsonSerializer.Serialize(Shortcuts));
        linkedNote = Note;
        if (Note is not null)
        {
            await GoReview();
            await ShowNotes();
            addressTaken = true;
            WriteAddress();
        }
        else await TakeAddressAsync();
        // Identity is entered without a phase switch, so the canvas is told the phase it opened on.
        await handle.InvokeVoidAsync("setPhase", active);
    }

    /// <summary>Take up the stored layout (an empty <c>{}</c> for a fresh sketch, which the bridge draws as
    /// nothing) and the revision it answered, as this tab's board. Every edit made here so far is in it, or the
    /// tab would not be asking.</summary>
    private async Task ReloadLayoutAsync()
    {
        if (handle is null) return;
        try
        {
            using var read = await Http.GetAsync($"api/map/{Slug}/sketch");
            read.EnsureSuccessStatusCode();
            Document.Hold(read);
            savedEdits = edits;
            var state = await read.Content.ReadFromJsonAsync<JsonElement>();
            await handle.InvokeVoidAsync("load", state);
        }
        catch { /* no saved layout / map not found — start blank */ }
    }

    /// <summary>Save what is drawn before a piece write that may write into the layout too.</summary>
    [JSInvokable]
    public async Task SaveLayoutNowAsync()
    {
        saveCts?.Cancel();
        await SaveAsync(CancellationToken.None);
    }

    /// <summary>Take up the stored layout where the studio wrote into it, as it does with a goal's recipe.</summary>
    [JSInvokable]
    public async Task TakeStudioLayoutAsync()
    {
        try
        {
            using var read = await Http.GetAsync($"api/map/{Slug}/sketch");
            if (read.IsSuccessStatusCode && read.Headers.ETag?.Tag != Document.Held) await ReloadLayoutAsync();
        }
        catch (HttpRequestException) { }
    }

    /// <summary>The map's name, for the crumb; the slug stands in until it arrives or where the map has none.</summary>
    private async Task LoadNameAsync()
    {
        try { mapName = (await Http.GetFromJsonAsync<MapDocumentDto>($"api/map/{Slug}"))?.Name; }
        catch { return; }
        StateHasChanged();
    }

    /// <summary>The name this tool's chords are registered and dropped under.</summary>
    private const string KeyOwner = "sketch-tool";

    private Task SetTool(string t) => handle.ArmAsync(tool = t);

    private async Task SetOperation(string o)
    {
        op = o;
        if (handle is not null) await handle.InvokeVoidAsync("setOperation", o);
    }

    private async Task OnModeChange(string picked)
    {
        if (handle is not null) await handle.InvokeVoidAsync("setMode", picked);
    }

    private async Task OnCentreX(double value)
    {
        if (handle is not null) await handle.InvokeVoidAsync("setCenter", value, centreZ);
    }

    private async Task OnCentreZ(double value)
    {
        if (handle is not null) await handle.InvokeVoidAsync("setCenter", centreX, value);
    }

    /// <summary>The map's symmetry, announced by the bridge on a load and on an edit.</summary>
    [JSInvokable]
    public void OnSymmetry(string mirrorMode, double cx, double cz)
    {
        mode = mirrorMode;
        centreX = cx;
        centreZ = cz;
        StateHasChanged();
    }

    private async Task ToggleMirror()
    {
        mirrorOn = !mirrorOn;
        if (handle is not null) await handle.InvokeVoidAsync("setMirrorVisible", mirrorOn);
    }

    private async Task ToggleShapes()
    {
        shapesOn = !shapesOn;
        if (handle is not null) await handle.InvokeVoidAsync("setShapesVisible", shapesOn);
    }

    private async Task ToggleChunks()
    {
        chunksOn = !chunksOn;
        if (handle is not null) await handle.InvokeVoidAsync("setChunkVisible", chunksOn);
    }

    private async Task ToggleBlocks()
    {
        blocksOn = !blocksOn;
        if (handle is not null) await handle.InvokeVoidAsync("setBlocksVisible", blocksOn);
    }

    private async Task ToggleRelief()
    {
        reliefOn = !reliefOn;
        if (handle is not null) await handle.InvokeVoidAsync("setReliefVisible", reliefOn);
    }

    private async Task ToggleSnap()
    {
        snapOn = !snapOn;
        if (handle is not null) await handle.InvokeVoidAsync("setSnap", snapOn);
    }

    private async Task OnFit()
    {
        if (handle is not null) await handle.InvokeVoidAsync("fitToBbox");
    }

    /// <summary>The layers switched off, by id: one set for the 2-D drawing and the 3-D preview, so taking a
    /// floor off to look under it is the same act in either.</summary>
    private readonly HashSet<string> hiddenLayers = [];

    private async Task ShowLayer((string Id, bool Shown) change)
    {
        if (change.Shown) hiddenLayers.Remove(change.Id); else hiddenLayers.Add(change.Id);
        if (handle is not null) await handle.InvokeVoidAsync("setLayerShown", change.Id, change.Shown);
        StateHasChanged();
    }

    private Task SetHeight((string Id, double Base, double Floor) e)
        => handle?.InvokeVoidAsync("setHeight", e.Id, e.Base, e.Floor).AsTask() ?? Task.CompletedTask;

    private Task SetLineBand((string Id, double Radius, string Ends, StatedRough? Rough) e)
        => handle?.InvokeVoidAsync("setLineBand", e.Id, e.Radius, e.Ends, e.Rough).AsTask() ?? Task.CompletedTask;

    private Task SetVertexHeight((string Id, int Idx, double Height) e)
    {
        // Keep the inspector's bound value in sync (the bridge doesn't echo it back) so the field shows
        // the committed height rather than reverting to the value from when the vertex was selected.
        selectedVertexHeight = e.Height;
        return handle?.InvokeVoidAsync("setVertexHeight", e.Id, e.Idx, e.Height).AsTask() ?? Task.CompletedTask;
    }

    // Edit one slope control's height in place (before Apply) — no bridge call, just the local model the
    // inspector's per-control input binds to.
    private void SetSlopeHeight((int Idx, double Height) e)
    {
        var control = slopeControls.FirstOrDefault(c => c.Idx == e.Idx);
        if (control is not null) control.Height = e.Height;
    }

    // Fit the surface plane through the marked controls (with their edited heights) and fill every vertex.
    private Task ApplySlope()
        => handle is null || selectedShapeId is null || slopeControls.Count < 2
            ? Task.CompletedTask
            : handle.InvokeVoidAsync("applySlope", selectedShapeId, JsonSerializer.Serialize(slopeControls)).AsTask();

    // ── Panel / inspector actions → the JS bridge ──────────────────────────────

    private Task SelectShape(string id) => handle?.InvokeVoidAsync("selectShape", id).AsTask() ?? Task.CompletedTask;
    private Task SelectGroup(string id) => handle?.InvokeVoidAsync("selectGroup", id).AsTask() ?? Task.CompletedTask;
    private Task Rotate(double deg) => handle?.InvokeVoidAsync("rotateSelected", deg).AsTask() ?? Task.CompletedTask;
    private Task ToggleOp(string id) => handle?.InvokeVoidAsync("toggleOp", id).AsTask() ?? Task.CompletedTask;
    private Task ToggleOverride(string id) => handle?.InvokeVoidAsync("toggleOverride", id).AsTask() ?? Task.CompletedTask;
    private Task DeleteShape(string id) => handle?.InvokeVoidAsync("deleteShape", id).AsTask() ?? Task.CompletedTask;
    private Task PromoteShape(string id) => handle?.InvokeVoidAsync("promoteShape", id).AsTask() ?? Task.CompletedTask;

    // ── Layer panel actions (S7b) ──────────────────────────────────────────────
    /// <summary>The layer open in the inspector, by id; it shows only in Ground and only while it is the layer drawn
    /// on, and a shape or a group picked after it takes the inspector back.</summary>
    private string? pickedLayerId;

    private bool GroundActive => DrawActive && !PlacesActive && !LayoutActive;

    private SketchLayerRow? PickedLayer => GroundActive && pickedLayerId is { } id && id == activeLayerId
        ? layerRows.FirstOrDefault(layer => layer.Id == id) : null;

    /// <summary>A row of the list: the layer becomes the one drawn on, and in Ground it opens in the inspector.</summary>
    private async Task PickLayer(string id)
    {
        if (id != activeLayerId && handle is not null) await handle.InvokeVoidAsync("switchLayer", id);
        pickedLayerId = GroundActive ? id : null;
    }

    private Task AddLayer() => handle?.InvokeVoidAsync("addLayer").AsTask() ?? Task.CompletedTask;

    private async Task DeleteLayer(string id)
    {
        pickedLayerId = null;
        hiddenLayers.Remove(id);
        if (handle is not null) await handle.InvokeVoidAsync("deleteLayer", id);
    }
    private Task RenameLayer((string Id, string Name) e) => handle?.InvokeVoidAsync("renameLayer", e.Id, e.Name).AsTask() ?? Task.CompletedTask;
    private Task SetLayerBaseY((string Id, double BaseY) e) => handle?.InvokeVoidAsync("setLayerBaseY", e.Id, e.BaseY).AsTask() ?? Task.CompletedTask;
    private Task SetLayerUnderside((string Id, UndersideSpec? Underside) e) =>
        handle?.InvokeVoidAsync("setLayerUnderside", e.Id,
            e.Underside is null ? null : JsonSerializer.Serialize(e.Underside, UndersideJson)).AsTask() ?? Task.CompletedTask;
    private static readonly JsonSerializerOptions UndersideJson = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };
    private Task ToggleMirrors(string groupId) => handle?.InvokeVoidAsync("toggleMirrors", groupId).AsTask() ?? Task.CompletedTask;
    private Task RenameGroup((string Id, string Name) e) => handle?.InvokeVoidAsync("renameGroup", e.Id, e.Name).AsTask() ?? Task.CompletedTask;

    // ── Bridge callbacks ───────────────────────────────────────────────────────

    /// <summary>A shape was selected on the canvas/panel (null = deselected).</summary>
    [JSInvokable]
    public void OnShapeSelected(string? id) { selectedShapeId = id; if (id is not null) { paintRuleId = null; pickedLayerId = null; } selectedVertexIdx = -1; slopeControls = []; StateHasChanged(); }

    /// <summary>One of the plan's own pieces was picked on the canvas (null = let go). It arrives whole
    /// rather than as an id: the bridge holds the structural pieces apart from the drawn shapes, so there is
    /// no list on this side to look one up in.</summary>
    [JSInvokable]
    public void OnStructuralSelected(string? json)
    {
        selectedStructural = json is null ? null : JsonSerializer.Deserialize<SketchStructuralRow>(json);
        if (selectedStructural is null) structuralNote = null;
        _ = LoadPieceSettingsAsync();
        _ = LoadRoomHouseAsync();
        StateHasChanged();
    }

    /// <summary>Every piece the canvas draws but a room's building, for Layout's list. The bridge holds the pieces,
    /// so it announces them whenever they are drawn again.</summary>
    [JSInvokable]
    public void OnPieces(string json)
    {
        pieceRows = JsonSerializer.Deserialize<List<SketchStructuralRow>>(json) ?? [];
        ReadFindingsSoon();
        StateHasChanged();
    }

    private Task PickPiece(string id) =>
        handle is null ? Task.CompletedTask : handle.InvokeVoidAsync("pickStructural", id).AsTask();

    /// <summary>Why a drag on a plan piece was not made — the intent's own sentence, or null where the move
    /// went through.</summary>
    [JSInvokable]
    public void OnStructuralNote(string? message) { structuralNote = message; StateHasChanged(); }

    /// <summary>Why a point could not be taken out of the selected outline, or null where the note is to go.</summary>
    [JSInvokable]
    public void OnEditNote(string? message) { editNote = message; StateHasChanged(); }

    /// <summary>Correct the height the selected region is held at. The bridge writes the number and the
    /// author's-height flag together.</summary>
    private Task TurnStructural(int quarters) =>
        selectedStructural is null || handle is null
            ? Task.CompletedTask
            : handle.InvokeVoidAsync("turnStructural", selectedStructural.Id, quarters).AsTask();

    private Task SetStructuralHeight(double height) =>
        selectedStructural is null || handle is null
            ? Task.CompletedTask
            : handle.InvokeVoidAsync("setStructuralHeight", selectedStructural.Id, height).AsTask();

    /// <summary>The shift-marked surface-slope control set changed on the canvas — each entry is a vertex index
    /// + its current height, which the inspector lets the author edit before fitting the plane.</summary>
    [JSInvokable]
    public void OnSlopeControls(string? shapeId, string json)
    {
        slopeControls = shapeId is null ? [] : (JsonSerializer.Deserialize<List<SketchSlopeControl>>(json) ?? []);
        StateHasChanged();
    }

    /// <summary>A polygon vertex was click-selected on the canvas (null shapeId = cleared).</summary>
    [JSInvokable]
    public void OnVertexSelected(string? shapeId, int idx, double height)
    {
        selectedVertexIdx = shapeId is null ? -1 : idx;
        selectedVertexHeight = height;
        StateHasChanged();
    }

    /// <summary>A group was selected in the panel (null = deselected).</summary>
    [JSInvokable]
    public void OnGroupSelected(string? id) { selectedGroupId = id; if (id is not null) { paintRuleId = null; pickedLayerId = null; } StateHasChanged(); }

    /// <summary>The paint rule open in the Palette phase's inspector, by id; picking a group or a shape closes
    /// it, since the inspector shows one thing.</summary>
    private string? paintRuleId;

    /// <summary>Open a rule in the inspector, letting go of the board's selection: the inspector shows one thing.</summary>
    private async Task SelectPaintRule(string id)
    {
        if (selectedShapeId is not null || selectedGroupId is not null)
            await (handle?.InvokeVoidAsync("selectShape", (string?)null).AsTask() ?? Task.CompletedTask);
        paintRuleId = id;
    }

    private Func<string, Task<string?>>? SendPaint => handle is { } bridge
        ? rules => bridge.InvokeAsync<string?>("setPaint", rules).AsTask() : null;

    private Task TintPaintRule(string? id) => handle?.InvokeVoidAsync("tintPaintRule", id).AsTask() ?? Task.CompletedTask;

    /// <summary>Whether the picked rule is still on the board — an undo can take it away.</summary>
    private bool PaintRuleOpen => paintRuleId is { } id
        && SketchPaintRuleSet.Parse(themes.PaintJson).Any(rule => SketchPaintRuleSet.IdOf(rule) == id);

    /// <summary>The board's finish changed on the bridge — a theme, an assignment, a room shell, the biome, or a
    /// whole document loaded or stepped back.</summary>
    [JSInvokable]
    public void OnThemes(string json)
    {
        themes = SketchThemes.Parse(json);
        // A brush naming a theme the board no longer has is an empty hand, not a stale one.
        if (themeBrush.Length > 0 && !themes.Documents.ContainsKey(themeBrush)) themeBrush = "";
        StateHasChanged();
    }

    /// <summary>The canvas changed the pieces or the selection.</summary>
    [JSInvokable]
    public void OnDressing(string json)
    {
        dressingJson = json;
        var selected = JsonNode.Parse(json)?["selected"];
        paintedId = selected?["kind"]?.GetValue<string>() is PieceKinds.Paint or PieceKinds.Flora ? selected["id"]?.GetValue<string>() : null;
        StateHasChanged();
    }

    private string? paintedId;

    /// <summary>The ground each paint rule took in the last paint, as the bridge announces it, JSON array text.</summary>
    private string paintClaimsJson = "[]";

    [JSInvokable]
    public void OnPaintRules(string json) { paintClaimsJson = json; StateHasChanged(); }

    /// <summary>The modifier stack and the one picked, as the bridge announces them.</summary>
    private SketchModifierState modifiers = SketchModifierState.Empty;

    [JSInvokable]
    public void OnModifiers(string json) { modifiers = SketchModifierState.Parse(json); StateHasChanged(); }

    /// <summary>Which layers the board the preview just built is made of, and which of them it is leaving
    /// out. The bridge keeps a hidden layer hidden across a rebuild, so this is where the two agree again
    /// after an edit — including a layer the author deleted, which comes back neither listed nor hidden.
    /// </summary>
    [JSInvokable]
    public void OnIsoLayers(string json)
    {
        var read = JsonSerializer.Deserialize<IsoLayersMessage>(json);
        hiddenLayers.Clear();
        foreach (var id in read?.Hidden ?? []) hiddenLayers.Add(id);
        StateHasChanged();
    }

    private sealed record IsoLayersMessage(IReadOnlyList<string> Layers, IReadOnlyList<string> Hidden);

    /// <summary>The shapes the build did not take as they were drawn.
    ///
    /// <para>The picture is the world the export builds, so where the drawing and the build disagree the
    /// screen shows the build and says nothing about the difference — and on a board of grey mass an absence
    /// is indistinguishable from ground nobody drew. Naming the shapes is what lets an author tell the two
    /// apart.</para>
    ///
    /// <para><b>Which of them lost is not derivable here, and the note does not claim it.</b> `SK13` carries
    /// its two shapes as <c>[add, subtract]</c> either way, and the same pair means opposite things: an
    /// override add on another layer fills the void and the <em>subtract</em> is what the world does not
    /// hold, while a plain add on the subtract's own layer draws nothing and the <em>add</em> is. So the
    /// note names the pair and the finding's own sentence, on hover, says what happened to which.</para>
    /// </summary>
    private IReadOnlyList<Finding> isoNotBuilt = [];

    /// <summary>Every finding behind the note, in full, for the tooltip: the rule and its own sentence.</summary>
    /// <summary>The build hands over everything it raised; this keeps the <b>declines</b>, which are the
    /// findings whose whole meaning is that a piece of what the author wrote is not in the world
    /// (<see cref="Severity.Decline"/>). A complaint about the same board is a remark on a world that came
    /// out as drawn — a stack whose list order reads against its own heights, a shape no group fans, a mass
    /// nothing walks onto — and naming its subjects under a note that says the drawing and the build differ
    /// says the opposite of what the finding says.</summary>
    [JSInvokable]
    public void OnIsoNotBuilt(string json)
    {
        var raised = JsonSerializer.Deserialize<List<Finding>>(json, Wire) ?? [];
        isoNotBuilt = [.. raised.Where(finding => finding.Severity == Severity.Decline)];
        Recheck();
        StateHasChanged();
    }

    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web);

    /// <summary>The bridge couldn't show the read-only 3-D preview; fall back to 2-D and disable the toggle.
    /// <paramref name="reason"/> is empty when WebGL itself is missing and the build's own sentence when the
    /// board would not build — two different things to do about it, so the note says which.</summary>
    [JSInvokable]
    public void OnIsoUnavailable(string? reason) => iso.MarkUnavailable(reason);

    /// <summary>The bridge pushed the current group→shape tree (on every layout change).</summary>
    [JSInvokable]
    public void OnLayout(string json)
    {
        var dto = JsonSerializer.Deserialize<SketchLayoutDto>(json);
        groups = dto?.Groups ?? [];
        shapes = dto?.Shapes ?? [];
        StateHasChanged();
    }

    /// <summary>The bridge pushed the layer list + active id (on layer add/switch/delete/edit).</summary>
    [JSInvokable]
    public void OnLayers(string json)
    {
        var dto = JsonSerializer.Deserialize<SketchLayersDto>(json);
        layerRows = dto?.Layers ?? [];
        activeLayerId = dto?.Active;
        StateHasChanged();
    }

    /// <summary>The canvas changed the active tool itself (e.g. auto-switch to select after a draw);
    /// keep the toolbar highlight truthful.</summary>
    [JSInvokable]
    public void OnToolChanged(string t)
    {
        tool = t;
        StateHasChanged();
    }

    /// <summary>The layout changed; schedule a debounced save.</summary>
    [JSInvokable]
    public void OnDirty(int groupCount)
    {
        edits++;
        StateHasChanged();
        ScheduleSave();
    }

    // ── Persistence: debounced PUT of the bridge's getState() ───────────────────

    private CancellationTokenSource? saveCts;

    private void ScheduleSave()
    {
        saveCts?.Cancel();
        saveCts = new CancellationTokenSource();
        _ = SaveDebouncedAsync(saveCts.Token);
    }

    private async Task SaveDebouncedAsync(CancellationToken token)
    {
        try { await Task.Delay(800, token); } catch (TaskCanceledException) { return; }
        await SaveAsync(token);
    }

    /// <summary>What the last save did, for the editor bar to say. Null while every save has landed.</summary>
    private string? saveError;
    /// <summary>What the studio answered the last save with: the refusal's findings, or the warnings a landed
    /// save carried.</summary>
    private IReadOnlyList<Finding> saveFindings = [];
    /// <summary>Where Identity's save stands, shown in the tool bar while Identity is up.</summary>
    private string? infoSave;

    /// <summary>What the bar says about saving, in every phase: Identity's save while Identity is up and has
    /// one to report, and the drawing's otherwise — Saving… while an edit waits for its debounced write, Saved once every edit has
    /// landed. A refused save says nothing here, because the Problems button already says it cannot save, and a
    /// view-only map says nothing at all.</summary>
    private string? SaveState
        => InfoActive && infoSave is not null ? infoSave
         : writeClosed || saveError is not null ? null
         : edits != savedEdits ? "Saving…" : "Saved";

    /// <summary>The write of the stored layout, which states the revision this tab's drawing stands on: a tab
    /// holding an older board than the studio's is refused (<c>RQ13</c>, 409) instead of writing it back over
    /// the newer one, and is then superseded until the layout is read again.</summary>
    private DocumentSave Document => document ??= new(Http);
    private DocumentSave? document;

    /// <summary>Edits made in this tab, and how many of them the last landed save carried. A save with nothing
    /// new to carry is not sent, so entering Review or leaving the tool writes only when something was
    /// drawn.</summary>
    private int edits, savedEdits;

    /// <summary>Store the bridge's state, and <b>read the answer</b>: the outcome is the only thing that says
    /// the drawing is not in the studio, and unread, the tool believes every edit landed, keeps drawing over
    /// a board the server last accepted several edits ago, and the author finds out by reloading — which is
    /// exactly when the work goes.</summary>
    private async Task SaveAsync(CancellationToken token)
    {
        if (handle is not { } bridge || writeClosed) return;
        var was = (saveError, saveFindings, savedEdits);
        var carrying = 0;
        var outcome = await Document.PutAsync($"api/map/{Slug}/sketch",
            async () =>
            {
                carrying = edits;
                return JsonContent.Create(await bridge.InvokeAsync<JsonElement>("getState", CancellationToken.None));
            },
            needed: () => edits != savedEdits, token);
        switch (outcome.Status)
        {
            case SaveStatus.Landed: savedEdits = carrying; saveError = null; saveFindings = outcome.Raised; ReadFindingsSoon(); break;
            case SaveStatus.Refused: saveError = outcome.Message; saveFindings = outcome.Raised; break;
        }
        if ((saveError, saveFindings, savedEdits) == was) return;
        Recheck();
        await InvokeAsync(StateHasChanged);
    }

    // ── Download: the finished map, from whichever phase the author is in ──

    private bool downloading;
    /// <summary>Why the last download did not happen, or null where it did or none was asked.</summary>
    private RefusalDto? downloadRefusal;
    /// <summary>Whether the export itself refused the map, which Configure is where to answer.</summary>
    private bool exportRefused;

    /// <summary>Save the drawing, build its world if the map has none yet, and hand the export to the browser.
    /// A world built once follows later edits on its own, so the build runs only the first time; a caller who
    /// may not edit the map downloads it as it is stored.</summary>
    private Task DownloadMap() => DownloadMap(overrideRefusals: false);

    /// <summary>Download the map though its rules refuse it: the refusals ride on the export as complaints.</summary>
    private Task DownloadOverriding() => DownloadMap(overrideRefusals: true);

    private async Task DownloadMap(bool overrideRefusals)
    {
        if (downloading || finishing) return;
        downloading = true;
        BeginBuild();
        try
        {
            if (handle is not null && await Access.MayEditMapAsync(Slug) && await StoreAndBuildAsync() is { } refused)
            {
                downloadRefusal = refused;
                return;
            }
            downloadRefusal = await MapDownload.SaveAsync(Http, JS, Slug, overrideRefusals);
            exportRefused = downloadRefusal is not null;
        }
        finally
        {
            downloading = false;
            EndBuild();
        }
    }

    // ── The finish: Review's last step builds the world and opens Configure ──

    private bool finishing;

    /// <summary>Save the drawing, build its world where the map has none yet — the build Download makes — and
    /// open the map in Configure, which a map holds once it has a world. A refused build stays here and opens
    /// the problems.</summary>
    private async Task FinishAsync()
    {
        if (downloading || finishing || handle is null) return;
        finishing = true;
        BeginBuild();
        try
        {
            if (await StoreAndBuildAsync() is { } refused) { downloadRefusal = refused; return; }
            Nav.NavigateTo($"maps/{Slug}/configure");
        }
        finally
        {
            finishing = false;
            EndBuild();
        }
    }

    private void BeginBuild()
    {
        downloadRefusal = null;
        exportRefused = false;
        Recheck();
        StateHasChanged();
    }

    private void EndBuild()
    {
        if (downloadRefusal is not null) popOpen = true;
        Recheck();
        StateHasChanged();
    }

    /// <summary>Flush the drawing and build the map's world from it where it has none. Answers why either was
    /// refused, or null when the map holds the drawing on screen and a world built from it.</summary>
    private async Task<RefusalDto?> StoreAndBuildAsync()
    {
        saveCts?.Cancel();
        await SaveAsync(CancellationToken.None);
        if (Document.Superseded) return ServerRefusal.Unanswered(saveError ?? DocumentSave.SupersededMessage);
        try
        {
            var state = await Http.GetFromJsonAsync<MapState>($"api/map/{Slug}/state");
            if (state?.Artifacts.World == true) return null;
            using var built = await Http.PostAsync($"api/map/{Slug}/sketch/finish", null);
            return built.IsSuccessStatusCode ? null : await MapDownload.RefusalAsync(built);
        }
        catch (HttpRequestException) { return ServerRefusal.Unanswered(MapDownload.Unreachable); }
    }

    // ── Problems: what stops the map and what the build left out, behind one tool-bar button ──

    /// <summary>Everything the studio last said about this map, as the list shows it: the download's refusal,
    /// the save's findings, then what the 3-D build left out.</summary>
    private List<Problem> problems = [];
    private bool popOpen;
    /// <summary>The one kind the list shows, when the canvas's "left out" button opened it.</summary>
    private ProblemKind? popOnly;

    private void Recheck()
    {
        IReadOnlyList<Finding> answered = [.. downloadRefusal?.Findings ?? [], .. saveFindings];
        var said = answered.Select(finding => (finding.Key, finding.Message)).ToHashSet();
        problems = Problem.Of([.. answered, .. boardFindings.Where(finding => !said.Contains((finding.Key, finding.Message))), .. isoNotBuilt]);
    }

    /// <summary>Whether something stops the map: a save or a download refused, or a play rule the export refuses
    /// on.</summary>
    private bool Stopped => saveError is not null || downloadRefusal is not null || boardFindings.Any(finding => finding.Refuses);

    private bool ProblemsShown => Stopped || problems.Count > 0;

    private int ProblemRules => problems.Select(p => (p.Kind, p.Finding.Key)).Distinct().Count();

    private string? StoppedWord => saveError is not null && downloadRefusal is null ? "Save blocked" : Stopped ? "Download blocked" : null;

    private string ProblemsLabel => StoppedWord
        ?? (problems.Any(p => p.Kind == ProblemKind.LeftOut) ? "Declined"
            : problems.All(p => p.Kind == ProblemKind.Report) ? "Reports" : "Complaints");

    /// <summary>The refusal's own sentence where it named no finding, which the list has no row for; the
    /// counts are the button's badge and the list itself.</summary>
    private string? UnlistedRefusal
    {
        get
        {
            var refusal = downloadRefusal ?? (saveError is not null && saveFindings.Count == 0 ? ServerRefusal.Unanswered(saveError) : null);
            return refusal is { Findings.Count: 0 } ? refusal.Message : null;
        }
    }

    /// <summary>Open Configure on each rule the export refused with, Configure being where those are answered —
    /// all but the board's play rules, which are answered on the drawing.</summary>
    private IReadOnlyDictionary<string, RenderFragment>? ConfigureActions =>
        exportRefused && downloadRefusal is { Findings.Count: > 0 } refusal
            ? refusal.Findings.Select(finding => finding.Key).Distinct()
                .Where(rule => rule != ExportRules.NotTraversable && boardFindings.All(finding => finding.Key != rule))
                .ToDictionary(rule => rule, _ => OpenConfigure)
            : null;

    // ── The board's play rules: GET /findings, the reading the export refuses on ──

    /// <summary>What the studio's rules say of the stored board and its pieces.</summary>
    private IReadOnlyList<Finding> boardFindings = [];
    private CancellationTokenSource? findingsCts;

    /// <summary>Ask the rules again once the drawing or its pieces have settled; a later change cancels the ask
    /// before it is sent, so a run of edits reads the board once.</summary>
    private void ReadFindingsSoon()
    {
        findingsCts?.Cancel();
        findingsCts = new CancellationTokenSource();
        _ = ReadFindingsAsync(findingsCts.Token);
    }

    private async Task ReadFindingsAsync(CancellationToken token)
    {
        try
        {
            await Task.Delay(1500, token);
            var read = await Http.GetFromJsonAsync<MapFindingsDto>($"api/map/{Slug}/findings", token);
            if (read is null || token.IsCancellationRequested) return;
            boardFindings = read.Findings;
        }
        catch (OperationCanceledException) { return; }
        catch (Exception fault) when (fault is HttpRequestException or JsonException) { return; }
        Recheck();
        await InvokeAsync(StateHasChanged);
    }

    private RenderFragment OpenConfigure => builder =>
    {
        builder.OpenComponent<Button>(0);
        builder.AddAttribute(1, nameof(Button.Href), $"maps/{Slug}/configure");
        builder.AddAttribute(2, nameof(Button.Icon), "settings-2");
        builder.AddAttribute(3, nameof(Button.ChildContent), (RenderFragment)(content => content.AddContent(0, "Open Configure")));
        builder.CloseComponent();
    };

    private void TogglePop(ProblemKind? only)
    {
        popOpen = !popOpen || popOnly != only;
        popOnly = only;
    }

    private void ClosePop() => popOpen = false;

    public async ValueTask DisposeAsync()
    {
        saveCts?.Cancel();
        following?.Cancel();
        history.Changed -= StateHasChanged;
        views.Changed -= StateHasChanged;
        notes.Changed -= StateHasChanged;
        try { await JS.InvokeVoidAsync("studio.unwatchTabShown", KeyOwner); } catch { }
        // Best-effort final flush of the last (<800 ms) change before tearing the handle down.
        await SaveAsync(CancellationToken.None);
        findingsCts?.Cancel();
        // A draft left with nothing drawn is discarded so an abandoned "New sketch" click doesn't linger on
        // the dashboard. The client gates on empty geometry to skip the call for real work; the server
        // re-checks the full pristine condition (default name, no authors, no shapes) before deleting.
        if (shapes.Count == 0 && groups.Count == 0 && !writeClosed)
        {
            try { await Http.DeleteAsync($"api/map/{Slug}/discard-if-empty"); } catch { }
        }
        try { await JS.InvokeVoidAsync("studio.unregisterKeys", KeyOwner); } catch { }
        if (handle is not null)
        {
            try { await handle.InvokeVoidAsync("dispose"); } catch { }
            try { await handle.DisposeAsync(); } catch { }
        }
        selfRef?.Dispose();
    }
}
