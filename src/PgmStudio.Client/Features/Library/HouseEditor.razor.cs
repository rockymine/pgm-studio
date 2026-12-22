using Microsoft.AspNetCore.Components;
using PgmStudio.Client.Components;
using PgmStudio.Contracts;
using PgmStudio.Vocabulary;

namespace PgmStudio.Client.Features.Library;

/// <summary>
/// Composes one whole building. Each part of the shell takes an ordered stack of saved styles, plus the knobs
/// that are not materials at all. The draft it edits is the <see cref="RoomStyleSaveRequest"/> itself, so what
/// is previewed and what is saved are the same value and the picture cannot promise a shell the save would not
/// build.
///
/// <para>A part with no bands is one the style does not override: it keeps the built-in finish, the way an
/// unbound theme bucket does. That is what makes the library worth having for a style that only changes its
/// roof.</para>
/// </summary>
public partial class HouseEditor
{
    [Parameter, EditorRequired] public string Entry { get; set; } = "";
    [Parameter] public EventCallback<string?> OnSaved { get; set; }
    [Parameter] public EventCallback<string> OnName { get; set; }

    /// <summary>The outline rows that are not one of the shell's own parts.</summary>
    private const string ComposedPart = "composed";
    private const string TrimPart = "trim";
    private const string PorchPart = "porch";
    private const string DoorPart = "door";

    private IReadOnlyList<StyleDto> styles = [];
    private IReadOnlyList<DoorOptionDto> doors = [];

    // The parts this house may be composed from. Names and ids only: the editor binds one by picking it, and
    // what it looks like is the picture that part's own library draws.
    private IReadOnlyList<RoofStyleSummary> roofs = [];
    private IReadOnlyList<StoreyStyleSummary> storeys = [];
    private IReadOnlyList<PorchStyleSummary> porches = [];

    /// <summary>The block shortlist the window and rail pickers offer. Windows and railings are chosen as a
    /// block rather than as a bound style: their metadata is geometry — which way a stair climbs, which half a
    /// slab fills — and a material would resolve that from where the cell sits.</summary>
    private IReadOnlyList<PaintBlockDto> blocks = [];

    private RoomStyleSaveRequest? draft;
    private long? editingId;
    /// <summary>Whether the seed folder states the open row, which the studio refuses to change or delete.</summary>
    private bool seeded;
    private string draftName = "";
    private string selected = ComposedPart;
    private string? note;
    private RoomStylePreviewDto? preview;

    private IEnumerable<IGrouping<string, StyleDto>> StylesByKind => styles.GroupBy(style => style.Kind);

    private StyleDto? StyleOf(long id) => styles.FirstOrDefault(style => style.Id == id);

    /// <summary>The shell part the outline has picked, or null when it has picked a row that is not one.</summary>
    private RoomPartInfo? Piece => RoomPartInfo.All.FirstOrDefault(part => part.Id == selected);

    private IReadOnlyList<EditorPart> Outline
    {
        get
        {
            if (draft is null) return [];
            List<EditorPart> rows =
            [
                new(ComposedPart, "Saved parts", "blocks", Badge: BoundParts),
                .. RoomPartInfo.All.Select(part => new EditorPart(
                    part.Id, part.Title, "layers", Badge: PartBadge(part))),
                new(TrimPart, "Frame and trim", "dot", Badge: TrimBadge),
                new(PorchPart, "Porch", "door-open",
                    Badge: draft.Porch is null ? "None" : PorchEdges.Name(draft.Porch.Edge)),
                new(DoorPart, "Doorway", "door-open",
                    Badge: doors.FirstOrDefault(door => door.Slug == draft.Door)?.Label ?? draft.Door),
            ];
            return rows;
        }
    }

    private string BoundParts
    {
        get
        {
            var bound = (draft!.RoofStyleId is not null ? 1 : 0) + (draft.PorchStyleId is not null ? 1 : 0)
                + (draft.Storeys.Count > 0 ? 1 : 0);
            return bound == 0 ? "None" : $"{bound} set";
        }
    }

    private string PartBadge(RoomPartInfo part)
    {
        if (!part.Stacked) return Single(part.Id).Name(styles, blocks) ?? "Default";
        var count = Bands(part.Id).Count;
        return count == 0 ? "Default" : $"{count} band{(count == 1 ? "" : "s")}";
    }

    private string TrimBadge
    {
        get
        {
            var bound = RoomPartInfo.Trim.Count(part => Single(part.Id).Bound);
            return bound == 0 ? "None" : $"{bound} set";
        }
    }

    private string Footnote => draft is null
        ? ""
        : $"{draft.StoreyCount} storey{(draft.StoreyCount == 1 ? "" : "s")} · {RoofForms.Name(draft.RoofForm).ToLowerInvariant()} roof"
          + $" · door {draft.DoorHeight} tall";

    /// <summary>The six lists the editor's pickers are built from, fetched together. None of them feeds
    /// another, and nothing renders until the last one lands, so a sequence costs the sum of six round trips
    /// where the page only ever waits on the slowest — and the styles are the slowest by an order of
    /// magnitude, since every row carries its own preview picture.</summary>
    protected override async Task OnInitializedAsync()
    {
        var doorsAsked = Library.RoomDoorsAsync();
        var blocksAsked = Library.BlocksAsync();
        var stylesAsked = Library.ListAsync<StyleDto>(LibraryKinds.Styles);
        var roofsAsked = Library.ListAsync<RoofStyleSummary>(LibraryKinds.Roofs);
        var storeysAsked = Library.ListAsync<StoreyStyleSummary>(LibraryKinds.Storeys);
        var porchesAsked = Library.ListAsync<PorchStyleSummary>(LibraryKinds.Porches);

        doors = await doorsAsked;
        blocks = await blocksAsked;
        styles = await stylesAsked;
        roofs = await roofsAsked;
        storeys = await storeysAsked;
        porches = await porchesAsked;
    }

    /// <summary>What the draft was loaded for. A parameter set that does not move the route is the host
    /// re-rendering — reloading there would re-read the row, report the name back up, and re-render the host
    /// again.</summary>
    private string? loaded;

    protected override async Task OnParametersSetAsync()
    {
        if (loaded == Entry) return;
        loaded = Entry;
        note = null;
        selected = ComposedPart;
        if (long.TryParse(Entry, out var id)) await Load(id);
        else StartNew();
        await OnName.InvokeAsync(draftName);
        await Preview();
    }

    private async Task SetName(string name)
    {
        draftName = name;
        await OnName.InvokeAsync(name);
    }

    /// <summary>Open a row — and redraw, because the pictures are cut to whatever is open: picking the roof is
    /// how an author asks to see the roof.</summary>
    private Task Pick(string part)
    {
        selected = part;
        return Preview();
    }

    /// <summary>Which picture is showing. The isometric and the three cuts answer different questions, so
    /// asking for one alone is the only way to read it at the size the stage can give it.</summary>
    private string view = HouseViews.All;

    private void SetView(string picked) => view = picked;

    /// <summary>The sample shell the house is drawn on — the editor's pictures and the row's card alike. It is
    /// saved with the row and is never part of the building a map stamps.</summary>
    private string Footprint => HouseFootprints.Canonical(draft?.Footprint);

    private Task SetFootprint(string id) => Knob(d => d with { Footprint = HouseFootprints.Canonical(id) });


    // ── the draft ──────────────────────────────────────────────────────────────────────────────────
    /// <summary>What a new house starts as: the shipped shell — a flat lid with a hole in it, no windows and
    /// no porch — so the first thing an author sees is what the export builds today and every knob turned from
    /// here is a visible change to it.</summary>
    private RoomStyleSaveRequest EmptyDraft(string name) => new(
        name, FloorDepth: 1, WallHeight: 7,
        RoofForm: RoofForms.Flat, Pitch: 1, Overhang: 0, RoofHole: true, RidgeCap: false,
        BorderWidth: 1, InlayInset: 2, StoreyCount: 1, StoreyClear: 0,
        Windows: NoWindows, Porch: null,
        Door: doors.FirstOrDefault()?.Slug ?? "", DoorHeight: 3,
        RoofStyleId: null, PorchStyleId: null, Storeys: [], Bands: []);

    private static readonly RoomWindowDto NoWindows =
        new(WindowForms.None, Block: BlockNames.IdOf("Glass Pane"), Data: 0, Sill: 2, Width: 2, Height: 2, Spacing: 3);

    /// <summary>The porch a style gets the moment one is switched on: two blocks of the front wall's strip,
    /// running its full width, under a lean-to with a fence along its open edges.</summary>
    private static readonly RoomPorchDto DefaultPorch =
        new(Depth: 2, Inset: 0, Edge: PorchEdges.Front, Roof: RoofForms.Gable, RailBlock: BlockNames.IdOf("Oak Fence"));

    private void StartNew()
    {
        editingId = null;
        seeded = false;
        draftName = "";
        draft = EmptyDraft(draftName);
    }

    private async Task Load(long id)
    {
        if (await Library.GetAsync<RoomStyleDetail>(LibraryKinds.Houses, id) is not { } detail)
        {
            note = "Couldn't load the house. Reload the page to try again.";
            draft = null;
            return;
        }
        editingId = detail.Id;
        seeded = detail.Seeded;
        draftName = detail.Name;
        // Every field the row states, not the ones the editor happens to draw a control for: a house loaded
        // through a shorter list and saved back writes the rest away, so a beam, a door head or a slab roof
        // would be lost by opening the row and pressing Save.
        draft = detail.AsSaveRequest();
    }

    // ── the band stacks ──────────────────────────────────────────────────────────────────────────
    /// <summary>One part's bands in stack order — what the rail lays out, and the order the ordinals are
    /// renumbered into after every edit so they stay 0..n-1 with no gaps.</summary>
    private List<RoomBandDto> Bands(string part)
        => [.. draft!.Bands.Where(band => band.Part == part).OrderBy(band => band.Ordinal)];

    // Only the parts that stack have an extent, so the roof is not among them: its depth at a cell is whatever
    // closes the step down to its neighbour.
    private int Extent(string part) => part switch
    {
        RoomParts.Floor => draft!.FloorDepth,
        _ => draft!.WallHeight,
    };

    /// <summary>The band a stack gains: one course of stone, which is what an unpainted wall already is.</summary>
    private static readonly SlotBlockDto NewBand = new(1, 0, Laid: false);

    private Task AddBand(string part)
    {
        if (draft is null) return Task.CompletedTask;
        var stack = Bands(part);
        return WriteBands(part, [.. stack, new RoomBandDto(part, stack.Count, 0, NewBand, 1)]);
    }

    private Task RemoveBand(string part, int ordinal)
        => WriteBands(part, [.. Bands(part).Where(band => band.Ordinal != ordinal)]);

    private Task BindBand(string part, int ordinal, SlotFill fill)
        => fill.Bound
            ? EditBand(part, ordinal, band => band with { StyleId = fill.StyleId, Block = fill.Block })
            : RemoveBand(part, ordinal);

    private Task SetBandHeight(string part, int ordinal, double value)
        => EditBand(part, ordinal, band => band with { Thickness = Math.Max(1, (int)value) });

    private Task EditBand(string part, int ordinal, Func<RoomBandDto, RoomBandDto> edit)
        => WriteBands(part, [.. Bands(part).Select(band => band.Ordinal == ordinal ? edit(band) : band)]);

    /// <summary>Replace one part's stack, renumbering it so an ordinal is always its position — the unique
    /// (room, part, ordinal) index the bands are stored under leaves no room for a gap.</summary>
    private Task WriteBands(string part, IReadOnlyList<RoomBandDto> stack)
    {
        if (draft is null) return Task.CompletedTask;
        var renumbered = stack.Select((band, at) => band with { Part = part, Ordinal = at });
        draft = draft with
        {
            Bands = [.. draft.Bands.Where(band => band.Part != part).Concat(renumbered)],
        };
        return Preview();
    }

    /// <summary>What fills a part that takes one material rather than a stack — a post, a sill, a verge, one
    /// zone of the floor's top course. Nothing unbinds it, which is the part keeping the built-in finish rather
    /// than resolving to nothing.</summary>
    private SlotFill Single(string part)
        => Bands(part).FirstOrDefault() is { } band ? new SlotFill(band.StyleId, band.Block) : SlotFill.None;

    private Task BindSingle(string part, SlotFill fill)
        => WriteBands(part, fill.Bound ? [new RoomBandDto(part, 0, fill.StyleId, fill.Block, 1)] : []);

    // ── the knobs ──────────────────────────────────────────────────────────────────────────────────
    private Task SetExtent(string part, double value) => Knob(d => part switch
    {
        RoomParts.Floor => d with { FloorDepth = Math.Max(1, (int)value) },
        _ => d with { WallHeight = Math.Max(1, (int)value) },
    });

    /// <summary>Which of the six roofs. The pitch and the ridge cap only mean anything on a sloped one and the
    /// hole only on the lid, so each is offered under the form rather than as a knob of its own.</summary>
    private Task SetForm(string form) => Knob(house => house with { RoofForm = RoofForms.Canonical(form) });

    private bool Sloped => RoofForms.Canonical(draft?.RoofForm) != RoofForms.Flat;

    private Task SetPitch(double value) => Knob(d => d with { Pitch = Math.Clamp((int)value, 1, 4) });

    private Task SetOverhang(double value) =>
        Knob(d => d with { Overhang = Math.Clamp((int)value, 0, 4) });

    private Task SetHole(bool open) => Knob(d => d with { RoofHole = open });

    private Task SetRidgeCap(bool capped) => Knob(d => d with { RidgeCap = capped });

    private Task SetBorderWidth(double value) =>
        Knob(d => d with { BorderWidth = Math.Clamp((int)value, 1, 4) });

    private Task SetInlayInset(double value) =>
        Knob(d => d with { InlayInset = Math.Clamp((int)value, 1, 8) });

    // ── the parts this house binds ─────────────────────────────────────────────────────────────────
    /// <summary>Bind a roof, or unbind it. Unbound is not "no roof" — it is this house describing its own,
    /// which is what every room style did before there were parts.</summary>
    private Task BindRoofStyle(string value) => Knob(house => house with { RoofStyleId = Picked(value) });

    private Task BindPorchStyle(string value) => Knob(house => house with { PorchStyleId = Picked(value) });

    /// <summary>A part id, or null for the unbound row — which is a house describing that part itself rather
    /// than not having one.</summary>
    private static long? Picked(string value) => long.TryParse(value, out var id) && id > 0 ? id : null;

    /// <summary>The rows a part list offers, newest first as the library answers them.</summary>
    private static IReadOnlyList<SelectOption> Parts(IEnumerable<(long Id, string Name)> rows)
        => [.. rows.Select(row => new SelectOption(row.Id.ToString(), row.Name))];

    /// <summary>The doors a room may be stamped with, as the library serves them.</summary>
    private IReadOnlyList<SelectOption> Doors
        => [.. doors.Select(door => new SelectOption(door.Slug, door.Label))];

    /// <summary>Add a storey on top. The stack reads ground-first, so a new one lands at the end — a building
    /// grows upward, and an author adding a floor is adding the one above the last.</summary>
    private Task AddStorey()
        => storeys.Count == 0
            ? Task.CompletedTask
            : WriteStack([.. draft!.Storeys, new RoomStoreyDto(storeys[0].Id, 0)]);

    private Task RemoveStorey(int index)
        => WriteStack([.. draft!.Storeys.Where((_, at) => at != index)]);

    private Task BindStorey(int index, string value)
        => EditStorey(index, storey => storey with
        {
            StoreyStyleId = long.TryParse(value, out var id) ? id : storey.StoreyStyleId,
        });

    /// <summary>The clear this storey takes <em>here</em>. Zero keeps the storey style's own, which is what
    /// lets one preset be a tall ground floor in one house and an ordinary room in another.</summary>
    private Task SetStoreysClear(int index, double value)
        => EditStorey(index, storey => storey with { Clear = Math.Clamp((int)value, 0, 16) });

    private Task EditStorey(int index, Func<RoomStoreyDto, RoomStoreyDto> edit)
        => WriteStack([.. draft!.Storeys.Select((storey, at) => at == index ? edit(storey) : storey)]);

    /// <summary>Move a storey one place through the building. The list <em>is</em> the order, so this is the
    /// whole of reordering — there is no ordinal to renumber.</summary>
    private Task MoveStorey(int index, int by)
    {
        var stack = draft!.Storeys.ToList();
        var to = index + by;
        if (to < 0 || to >= stack.Count) return Task.CompletedTask;
        (stack[index], stack[to]) = (stack[to], stack[index]);
        return WriteStack(stack);
    }

    private Task WriteStack(IReadOnlyList<RoomStoreyDto> stack) => Knob(d => d with { Storeys = stack });

    /// <summary>Bands of wall the bound stack spends: each storey's clear, plus one for the slab under every
    /// storey but the ground. Computed here rather than asked for, since the caption is about the stack the
    /// author is holding and the summary already carries every clear it needs.</summary>
    private int StackBands => draft!.Storeys
        .Select(storey => Math.Max(3, storey.Clear > 0 ? storey.Clear : ClearOf(storey.StoreyStyleId)))
        .Sum() + Math.Max(0, draft.Storeys.Count - 1);

    /// <summary>A bound storey style's own clear, or the three a room is at least where the binding names one
    /// this library no longer holds.</summary>
    private int ClearOf(long storeyStyleId)
        => storeys.FirstOrDefault(storey => storey.Id == storeyStyleId)?.Clear ?? 3;

    // ── the storeys the house counts for itself ────────────────────────────────────────────────────
    /// <summary>How many storeys are stacked inside. One is the building every style was before there were
    /// storeys, so the whole feature starts switched off.</summary>
    private Task SetStoreys(double value) =>
        Knob(d => d with { StoreyCount = Math.Clamp((int)value, 1, 8) });

    /// <summary>The air in each storey. Zero defers to the wall height, so a style that never touches this
    /// stacks storeys as tall as its wall already was.</summary>
    private Task SetStoreyClear(double value) =>
        Knob(d => d with { StoreyClear = Math.Clamp((int)value, 0, 16) });

    /// <summary>The clear height each storey actually builds at — what the caption reports, since a stored 0
    /// means "the wall height" and an author reading "0 blocks of air" would have to work that out.</summary>
    private int EffectiveClear => Math.Max(3, draft!.StoreyClear > 0 ? draft.StoreyClear : draft.WallHeight);

    /// <summary>Bands of wall the counted storeys spend: each storey's clear, plus one slab between each pair.</summary>
    private int StoreyBands => draft!.StoreyCount * EffectiveClear + draft.StoreyCount - 1;

    // ── the windows ────────────────────────────────────────────────────────────────────────────────
    private RoomWindowDto Windows => draft?.Windows ?? NoWindows;

    private bool Glazing => WindowForms.Canonical(Windows.Form) != WindowForms.None;

    /// <summary>Switching form carries the block with it only where the new form can use it — a lattice needs
    /// stairs and a band needs slabs, and a pane block turned into a stair facing is a solid patch of wall — so
    /// each form brings its own default block rather than inheriting the last one.</summary>
    private Task SetWindowForm(string picked) => Window(window =>
    {
        var form = WindowForms.Canonical(picked);
        return window with { Form = form, Block = DefaultWindowBlock(form), Data = 0 };
    });

    private static int DefaultWindowBlock(string form) => form switch
    {
        WindowForms.StairLattice => BlockNames.IdOf("Oak Stairs"),
        WindowForms.SlabBanded => BlockNames.IdOf("Oak Wood Slab"),
        _ => BlockNames.IdOf("Glass Pane"),
    };

    private Task PickWindowBlock(PaintBlockDto block)
        => Window(window => window with { Block = block.Id, Data = block.Data });

    private Task Window(Func<RoomWindowDto, RoomWindowDto> edit)
        => Knob(d => d with { Windows = edit(d.Windows ?? NoWindows) });

    private Task SetWindows(RoomWindowDto window) => Knob(d => d with { Windows = window });

    // ── the gable ──────────────────────────────────────────────────────────────────────────────────
    /// <summary>Whether the gable carries an opening of its own. Absent is a blank gable, not an opening of
    /// form "none" — the form it would come back at is the one the author last chose.</summary>
    private bool Gabled => draft?.GableWindows is not null;

    /// <summary>Cut windows into the gable or leave it blank; asking for the state it is in changes nothing.</summary>
    private Task SetGableWindowsOn(bool on) => on == Gabled ? Task.CompletedTask : ToggleGableWindows();

    private Task ToggleGableWindows() => Knob(d => d with
    {
        // A gable starts from the wall's own window, because a building whose gable is glazed differently
        // from its wall is a decision rather than a default.
        GableWindows = d.GableWindows is null ? (d.Windows ?? NoWindows) with { Sill = 1 } : null,
    });

    private Task SetGableWindows(RoomWindowDto window) => Knob(d => d with { GableWindows = window });

    // ── the timber frame ───────────────────────────────────────────────────────────────────────────
    /// <summary>Whether the wall is framed. A beam is a log and only a log (<c>HS1</c>), so the frame an
    /// author switches on starts as one rather than as a block the gate would refuse.</summary>
    private bool Beamed => draft?.Beams is not null;

    /// <summary>Frame the wall or not; asking for the state it is in changes nothing.</summary>
    private Task SetBeams(bool on) => on == Beamed ? Task.CompletedTask : ToggleBeams();

    private Task ToggleBeams() => Knob(d => d with
    {
        Beams = d.Beams is null ? new RoomBeamDto(Block: BlockNames.IdOf("Oak Log"), Data: 0, Reach: 3) : null,
    });

    private Task PickBeamBlock(PaintBlockDto block)
        => Beams(beams => beams with { Block = block.Id, Data = block.Data });

    private Task SetBeamReach(double value)
        => Beams(beams => beams with { Reach = Math.Clamp((int)value, 0, 16) });

    private Task Beams(Func<RoomBeamDto, RoomBeamDto> edit)
        => Knob(d => d.Beams is null ? d : d with { Beams = edit(d.Beams) });

    // ── the slab a roof steps in ───────────────────────────────────────────────────────────────────
    /// <summary>Whether the roof climbs half a block at a time. -1 is a roof laid in whole blocks, which is
    /// what every style is until a slab is named.</summary>
    private bool Slabbed => (draft?.RoofSlab ?? -1) >= 0;

    /// <summary>Whether the roof is laid in stairs. -1 is a roof laid in cubes.</summary>
    private bool Staired => (draft?.RoofStair ?? -1) >= 0;

    private Task StepInBlocks() => Knob(d => d with { RoofSlab = -1, RoofSlabData = 0, RoofStair = -1 });

    private Task StepInSlabs()
        => Knob(d => d with { RoofSlab = BlockNames.IdOf("Oak Wood Slab"), RoofSlabData = 0, RoofStair = -1 });

    private Task StepInStairs() => Knob(d => d with { RoofSlab = -1, RoofSlabData = 0, RoofStair = BlockNames.IdOf("Oak Stairs") });

    private Task PickRoofStair(PaintBlockDto block) => Knob(d => d with { RoofStair = block.Id });

    private Task SetRoofWear(double value)
        => Knob(d => d with { RoofWear = Math.Clamp((int)value, 0, 100) / 100.0 });

    private Task PickRoofSlab(PaintBlockDto block)
        => Knob(d => d with { RoofSlab = block.Id, RoofSlabData = block.Data });

    // ── the doorway ────────────────────────────────────────────────────────────────────────────────
    private Task SetDoorWidth(double value)
        => Knob(d => d with { DoorWidth = Math.Clamp((int)value, 1, 8) });

    /// <summary>States a width, starting from the two a house takes, or leaves the doorway's default.</summary>
    private Task SetDoorWidthStated(bool stated) => stated == (draft?.DoorWidth is not null)
        ? Task.CompletedTask
        : Knob(d => d with { DoorWidth = stated ? 2 : null });

    /// <summary>Whether a lintel is stated. Without one the wall simply carries over the opening.</summary>
    private bool Headed => draft?.DoorHead is not null;

    /// <summary>Whether the head's middle is spanned at all — a square head is its two corners and nothing
    /// between, so it has no fill to choose.</summary>
    private bool DoorHeadFilled => DoorHeadForms.Canonical(draft?.DoorHead?.Form) == DoorHeadForms.Arched;

    private static readonly IReadOnlyList<SelectOption> DoorHeadFormOptions =
        [.. DoorHeadForms.All.Select(form => new SelectOption(form.Id, form.Name))];

    private static readonly IReadOnlyList<SelectOption> DoorHeadFillOptions =
        [.. DoorHeadFills.All.Select(fill => new SelectOption(fill.Id, fill.Name))];

    /// <summary>Head the doorway or not; asking for the state it is in changes nothing.</summary>
    private Task SetDoorHeadOn(bool on) => on == Headed ? Task.CompletedTask : ToggleDoorHead();

    private Task ToggleDoorHead() => Knob(d => d with
    {
        // Oak stairs over an upside-down oak slab: one material, which is what HS4 asks of the pair.
        DoorHead = d.DoorHead is null
            ? new RoomDoorHeadDto(DoorHeadForms.Arched, Block: BlockNames.IdOf("Oak Stairs"), DoorHeadFills.UpperSlab, FillBlock: BlockNames.IdOf("Oak Wood Slab"), FillData: 0)
            : null,
    });

    private Task SetDoorHeadForm(string picked)
        => Head(head => head with { Form = DoorHeadForms.Canonical(picked) });

    private Task SetDoorHeadFill(string picked)
        => Head(head => head with { Fill = DoorHeadFills.Canonical(picked) });

    private Task PickDoorHeadBlock(PaintBlockDto block) => Head(head => head with { Block = block.Id });

    private Task PickDoorHeadFill(PaintBlockDto block)
        => Head(head => head with { FillBlock = block.Id, FillData = block.Data });

    private Task Head(Func<RoomDoorHeadDto, RoomDoorHeadDto> edit)
        => Knob(d => d.DoorHead is null ? d : d with { DoorHead = edit(d.DoorHead) });

    // ── the porch ──────────────────────────────────────────────────────────────────────────────────
    private RoomPorchDto? Porch => draft?.Porch;

    /// <summary>A porch is present or it is not — an absent one is not a porch of depth nothing, because the
    /// depth it would come back at is the one the author last set.</summary>
    private Task SetPorchOn(bool on) => Knob(d => d with { Porch = on ? d.Porch ?? DefaultPorch : null });

    private Task SetPorchDepth(double value) =>
        Deck(porch => porch with { Depth = Math.Clamp((int)value, 1, 8) });

    private Task SetPorchInset(double value) =>
        Deck(porch => porch with { Inset = Math.Clamp((int)value, 0, 8) });

    private Task SetPorchEdge(string edge) => Deck(porch => porch with { Edge = PorchEdges.Canonical(edge) });

    private Task SetPorchRoof(string form) => Deck(porch => porch with { Roof = RoofForms.Canonical(form) });

    private Task PickRailBlock(PaintBlockDto block) => Deck(porch => porch with { RailBlock = block.Id });

    private Task SetRail(bool railed) =>
        Deck(porch => porch with { RailBlock = !railed ? 0 : porch.RailBlock > 0 ? porch.RailBlock : DefaultPorch.RailBlock });

    private Task Deck(Func<RoomPorchDto, RoomPorchDto> edit)
        => draft?.Porch is { } porch ? Knob(d => d with { Porch = edit(porch) }) : Task.CompletedTask;

    private Task SetDoor(string door) => Knob(house => house with { Door = door });

    private Task SetDoorHeight(double value) => Knob(d => d with { DoorHeight = Math.Max(1, (int)value) });

    private Task Knob(Func<RoomStyleSaveRequest, RoomStyleSaveRequest> edit)
    {
        if (draft is null) return Task.CompletedTask;
        draft = edit(draft);
        return Preview();
    }


    // ── preview + save ─────────────────────────────────────────────────────────────────────────────
    // Both go through the same request value: the preview is what the save would compose to.
    private async Task Preview()
    {
        preview = draft is null
            ? null
            : await Library.DraftPreviewAsync<RoomStylePreviewDto>(
                LibraryKinds.Houses, Saveable(draft), Footprint, CutPart);
        StateHasChanged();
    }

    /// <summary>Which part the pictures are cut to: the outline row that is open, where that row is a part of
    /// the building. The rows that are not — what it is composed from, its trim, its porch, its doorway — are
    /// read against the whole shell, because none of them is a band of it.</summary>
    private string? CutPart => RoomPartInfo.All.Any(part => part.Id == selected) ? selected : null;

    private RoomStyleSaveRequest Saveable(RoomStyleSaveRequest current) => current with
    {
        Name = string.IsNullOrWhiteSpace(draftName) ? current.Name : draftName.Trim(),
    };

    private async Task Save()
    {
        if (draft is null || string.IsNullOrWhiteSpace(draftName)) return;
        var request = Saveable(draft);
        var saved = editingId is { } id
            ? await Library.UpdateAsync<RoomStyleDetail>(LibraryKinds.Houses, id, request)
            : await Library.CreateAsync<RoomStyleDetail>(LibraryKinds.Houses, request);
        if (saved is null) { note = "Couldn't save the house. Try again."; return; }
        note = editingId is null ? "Added to the library." : "Saved.";
        await OnSaved.InvokeAsync("saved");
        if (editingId is null) Nav.NavigateTo($"/library/{LibraryKinds.HousesSlug}/{saved.Id}");
        else editingId = saved.Id;
    }

    private async Task SaveAsCopy()
    {
        if (draft is null) return;
        var copy = await Library.CreateAsync<RoomStyleDetail>(LibraryKinds.Houses,
            Saveable(draft) with { Name = $"{draftName.Trim()} copy" });
        if (copy is null) { note = "Couldn't save a copy of the house. Try again."; return; }
        Nav.NavigateTo($"/library/{LibraryKinds.HousesSlug}/{copy.Id}");
    }

    private async Task Delete()
    {
        if (editingId is not { } id) return;
        await Library.DeleteAsync(LibraryKinds.Houses, id);
        Nav.NavigateTo($"/library/{LibraryKinds.HousesSlug}");
    }
}
