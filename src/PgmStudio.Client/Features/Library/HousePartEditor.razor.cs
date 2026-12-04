using Microsoft.AspNetCore.Components;
using PgmStudio.Client.Components;
using PgmStudio.Contracts;
using PgmStudio.Vocabulary;

namespace PgmStudio.Client.Features.Library;

/// <summary>
/// Authors one house part. One editor for a roof, a storey and a porch because they are the same act — pick a
/// form, bind styles to that kind's pieces, turn that kind's knobs — and what differs between them is
/// <see cref="PartKindInfo"/>, which is data.
///
/// <para>Exactly one of the three drafts is non-null, and which one is the kind. They are kept as the request
/// types rather than as a shared shape because a roof and a porch state different things, and a type that held
/// both would be two records wearing one name.</para>
/// </summary>
public partial class HousePartEditor
{
    [Parameter, EditorRequired] public PartKindInfo Part { get; set; } = default!;
    [Parameter, EditorRequired] public string Entry { get; set; } = "";
    [Parameter] public EventCallback<string?> OnSaved { get; set; }
    [Parameter] public EventCallback<string> OnName { get; set; }

    /// <summary>The outline row the kind's own knobs sit on, and the one a storey's windows sit on.</summary>
    private const string KnobsPart = "knobs";
    private const string WindowsPart = "windows";

    // The few block ids the editor names. Literals because the client references Contracts only — Blocks lives
    // in Minecraft, which is the export's layer and not the browser's.
    private const int OakStairs = 53, GlassPane = 102, WoodenSlab = 126, OakFence = 85;

    private static readonly RoomWindowDto NoWindows =
        new(WindowForms.None, Block: GlassPane, Data: 0, Sill: 2, Width: 2, Height: 2, Spacing: 3);

    private IReadOnlyList<StyleDto> styles = [];
    private IReadOnlyList<PaintBlockDto> blocks = [];
    private RoofStyleSaveRequest? roof;
    private StoreyStyleSaveRequest? storey;
    private PorchStyleSaveRequest? porch;
    private long? editingId;
    /// <summary>Whether the seed folder states the open row, which the studio refuses to change or delete.</summary>
    private bool seeded;
    private string draftName = "";
    private string selected = KnobsPart;
    private string? note;
    private RoomStylePreviewDto? preview;

    private IEnumerable<IGrouping<string, StyleDto>> StylesByKind => styles.GroupBy(style => style.Kind);

    private StyleDto? StyleOf(long id) => styles.FirstOrDefault(style => style.Id == id);

    /// <summary>The stacked piece the outline has picked, or null when it has picked something else.</summary>
    private RoomPartInfo? Stacked => Part.Stacked.FirstOrDefault(piece => piece.Id == selected);

    /// <summary>The single-material piece the outline has picked, or null when it has picked something else.</summary>
    private RoomPartInfo? SingleBound => Part.Single.FirstOrDefault(piece => piece.Id == selected);

    private IReadOnlyList<EditorPart> Outline
    {
        get
        {
            List<EditorPart> rows = [new(KnobsPart, Part.KnobsTitle, Part.Kind.Icon, Badge: KnobsBadge)];
            if (storey is not null)
            {
                rows.Add(new EditorPart(WindowsPart, "Windows", "grid",
                    Badge: WindowForms.Name(storey.Windows.Form)));
            }
            rows.AddRange(Part.Stacked.Select(piece => new EditorPart(
                piece.Id, piece.Title, "layers",
                Badge: Bands(piece.Id).Count is var n and > 0 ? $"{n} band{(n == 1 ? "" : "s")}" : "Default")));
            rows.AddRange(Part.Single.Select(piece => new EditorPart(
                piece.Id, piece.Title, "dot",
                Badge: Single(piece.Id).Name(styles, blocks) ?? "Default")));
            return rows;
        }
    }

    private string KnobsBadge => roof is not null ? RoofForms.Name(roof.Form)
        : storey is not null ? $"{storey.Clear} clear"
        : porch is not null ? $"{porch.Depth} deep"
        : "";

    protected override async Task OnInitializedAsync()
    {
        blocks = await Library.BlocksAsync();
        styles = await Library.ListAsync<StyleDto>(LibraryKinds.Styles);
    }

    /// <summary>What the draft was loaded for. A parameter set that does not move the route is the host
    /// re-rendering — reloading there would re-read the row, report the name back up, and re-render the host
    /// again.</summary>
    private string? loaded;

    protected override async Task OnParametersSetAsync()
    {
        if (loaded == $"{Part.Kind.Slug}/{Entry}") return;
        loaded = $"{Part.Kind.Slug}/{Entry}";
        note = null;
        selected = KnobsPart;
        Clear();
        if (long.TryParse(Entry, out var id)) await Load(id);
        else StartNew();
        await OnName.InvokeAsync(draftName);
        await Preview();
    }

    private void StartNew()
    {
        editingId = null;
        seeded = false;
        draftName = "";
        switch (Part.Kind.Slug)
        {
            case LibraryKinds.RoofsSlug:
                roof = new RoofStyleSaveRequest("", RoofForms.Gable, 1, 1, false, false, []);
                break;
            case LibraryKinds.StoreysSlug:
                storey = new StoreyStyleSaveRequest("", 3, 1, 2, NoWindows, []);
                break;
            default:
                porch = new PorchStyleSaveRequest("", 2, 0, PorchEdges.Front, RoofForms.Gable, OakFence);
                break;
        }
    }

    private async Task Load(long id)
    {
        switch (Part.Kind.Slug)
        {
            case LibraryKinds.RoofsSlug:
                if (await Library.GetAsync<RoofStyleDetail>(Part.Kind, id) is not { } roofDetail)
                {
                    note = Unreadable;
                    return;
                }
                (editingId, draftName) = (roofDetail.Id, roofDetail.Name);
                seeded = roofDetail.Seeded;
                roof = new RoofStyleSaveRequest(
                    roofDetail.Name, roofDetail.Form, roofDetail.Pitch,
                    roofDetail.Overhang, roofDetail.RoofHole, roofDetail.RidgeCap, roofDetail.Bands,
                    roofDetail.RoofSlab, roofDetail.RoofSlabData, roofDetail.RoofStair, roofDetail.RoofWear);
                break;
            case LibraryKinds.StoreysSlug:
                if (await Library.GetAsync<StoreyStyleDetail>(Part.Kind, id) is not { } storeyDetail)
                {
                    note = Unreadable;
                    return;
                }
                (editingId, draftName) = (storeyDetail.Id, storeyDetail.Name);
                seeded = storeyDetail.Seeded;
                storey = new StoreyStyleSaveRequest(
                    storeyDetail.Name, storeyDetail.Clear, storeyDetail.BorderWidth, storeyDetail.InlayInset,
                    storeyDetail.Windows, storeyDetail.Bands);
                break;
            default:
                if (await Library.GetAsync<PorchStyleDetail>(Part.Kind, id) is not { } porchDetail)
                {
                    note = Unreadable;
                    return;
                }
                (editingId, draftName) = (porchDetail.Id, porchDetail.Name);
                seeded = porchDetail.Seeded;
                porch = new PorchStyleSaveRequest(
                    porchDetail.Name, porchDetail.Depth, porchDetail.Inset, porchDetail.Edge,
                    porchDetail.Roof, porchDetail.RailBlock);
                break;
        }
    }

    private const string Unreadable = "Couldn't load the part. Reload the page to try again.";

    private void Clear() => (roof, storey, porch) = (null, null, null);

    private async Task SetName(string name)
    {
        draftName = name;
        await OnName.InvokeAsync(name);
    }

    private void Pick(string part) => selected = part;

    /// <summary>Which picture is showing. The isometric and the three cuts answer different questions, so
    /// asking for one alone is the only way to read it at the size the stage can give it.</summary>
    private string view = HouseViews.All;

    private void SetView(string picked) => view = picked;

    /// <summary>The sample the preview is drawn on. It changes what the picture is taken over and nothing
    /// about what would be saved.</summary>
    private string footprint = HouseFootprints.Default;

    private Task SetFootprint(string id)
    {
        footprint = id;
        return Preview();
    }


    // ── the band stacks ──────────────────────────────────────────────────────────────────────────
    /// <summary>The bands the open draft carries, whichever kind it is. A porch has none, so it answers
    /// empty and the markup that would list them never renders.</summary>
    private IReadOnlyList<RoomBandDto> Bindings =>
        (IReadOnlyList<RoomBandDto>?)roof?.Bands ?? storey?.Bands ?? [];

    private List<RoomBandDto> Bands(string part)
        => [.. Bindings.Where(band => band.Part == part).OrderBy(band => band.Ordinal)];

    /// <summary>The band a stack gains: one course of stone, which is what an unpainted wall already is.</summary>
    private static readonly SlotBlockDto NewBand = new(1, 0, Laid: false);

    private Task AddBand(string part)
    {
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
    /// (owner, part, ordinal) index the bands are stored under leaves no room for a gap.</summary>
    private Task WriteBands(string part, IReadOnlyList<RoomBandDto> stack)
    {
        var renumbered = stack.Select((band, at) => band with { Part = part, Ordinal = at });
        IReadOnlyList<RoomBandDto> next = [.. Bindings.Where(band => band.Part != part).Concat(renumbered)];
        if (roof is not null) roof = roof with { Bands = next };
        else if (storey is not null) storey = storey with { Bands = next };
        return Preview();
    }

    private SlotFill Single(string part)
        => Bands(part).FirstOrDefault() is { } band ? new SlotFill(band.StyleId, band.Block) : SlotFill.None;

    /// <summary>Whether a part has a block or a pattern on it. A zone is not a zone until something names it — the floor
    /// part shows through instead — so the numbers that shape one (a border's width, an inlay's inset) decide
    /// nothing until then, and a knob that decides nothing should say so rather than sit there turning.</summary>
    private bool Bound(string part) => Bands(part).Count > 0;

    private Task BindSingle(string part, SlotFill fill)
        => WriteBands(part, fill.Bound ? [new RoomBandDto(part, 0, fill.StyleId, fill.Block, 1)] : []);

    // ── the roof's knobs ───────────────────────────────────────────────────────────────────────────
    private bool Sloped => RoofForms.Canonical(roof?.Form) != RoofForms.Flat;

    private Task SetForm(string form) => Roof(roof => roof with { Form = RoofForms.Canonical(form) });

    private Task SetPitch(double value) => Roof(r => r with { Pitch = Math.Clamp((int)value, 1, 4) });

    private Task SetOverhang(double value)
        => Roof(r => r with { Overhang = Math.Clamp((int)value, 0, 4) });

    private Task SetHole(bool open) => Roof(r => r with { RoofHole = open });

    private Task SetRidgeCap(bool capped) => Roof(r => r with { RidgeCap = capped });

    /// <summary>Whether the roof climbs half a block at a time. -1 is a roof laid in whole blocks, which is
    /// what a row is until a slab is named.</summary>
    private bool Slabbed => (roof?.RoofSlab ?? -1) >= 0;

    /// <summary>Whether the roof is laid in stairs. -1 is a roof laid in cubes.</summary>
    private bool Staired => (roof?.RoofStair ?? -1) >= 0;

    private Task StepInBlocks() => Roof(r => r with { RoofSlab = -1, RoofSlabData = 0, RoofStair = -1 });

    private Task StepInSlabs()
        => Roof(r => r with { RoofSlab = 126, RoofSlabData = 0, RoofStair = -1 });   // wooden slab

    private Task StepInStairs() => Roof(r => r with { RoofSlab = -1, RoofSlabData = 0, RoofStair = 53 });   // oak stairs

    private Task PickRoofStair(PaintBlockDto block) => Roof(r => r with { RoofStair = block.Id });

    private Task SetRoofWear(double value)
        => Roof(r => r with { RoofWear = Math.Clamp((int)value, 0, 100) / 100.0 });

    private Task PickRoofSlab(PaintBlockDto block)
        => Roof(r => r with { RoofSlab = block.Id, RoofSlabData = block.Data });

    // ── the storey's knobs ─────────────────────────────────────────────────────────────────────────
    private bool Glazing => WindowForms.Canonical(storey?.Windows.Form) != WindowForms.None;

    private Task SetClear(double value)
        => Storey(s => s with { Clear = Math.Clamp((int)value, 3, 16) });

    private Task SetBorderWidth(double value)
        => Storey(s => s with { BorderWidth = Math.Clamp((int)value, 1, 4) });

    private Task SetInlayInset(double value)
        => Storey(s => s with { InlayInset = Math.Clamp((int)value, 1, 8) });

    private Task SetWindows(RoomWindowDto window) => Storey(s => s with { Windows = window });

    // ── the porch's knobs ──────────────────────────────────────────────────────────────────────────
    private Task SetPorchDepth(double value)
        => Porch(p => p with { Depth = Math.Clamp((int)value, 1, 8) });

    private Task SetPorchInset(double value)
        => Porch(p => p with { Inset = Math.Clamp((int)value, 0, 8) });

    private Task SetPorchEdge(string edge) => Porch(porch => porch with { Edge = PorchEdges.Canonical(edge) });

    private Task SetPorchRoof(string form) => Porch(porch => porch with { Roof = RoofForms.Canonical(form) });

    private Task SetRail(bool railed) => Porch(p => p with { RailBlock = railed ? (p.RailBlock > 0 ? p.RailBlock : OakFence) : 0 });

    private Task PickRailBlock(PaintBlockDto block) => Porch(p => p with { RailBlock = block.Id });

    // ── editing and previewing ─────────────────────────────────────────────────────────────────────
    private Task Roof(Func<RoofStyleSaveRequest, RoofStyleSaveRequest> edit)
    {
        if (roof is null) return Task.CompletedTask;
        roof = edit(roof);
        return Preview();
    }

    private Task Storey(Func<StoreyStyleSaveRequest, StoreyStyleSaveRequest> edit)
    {
        if (storey is null) return Task.CompletedTask;
        storey = edit(storey);
        return Preview();
    }

    private Task Porch(Func<PorchStyleSaveRequest, PorchStyleSaveRequest> edit)
    {
        if (porch is null) return Task.CompletedTask;
        porch = edit(porch);
        return Preview();
    }

    /// <summary>Re-draw the sample building from the draft as it stands. Composed server-side by exactly the
    /// path a save would take, so the picture and the save cannot disagree.</summary>
    private async Task Preview()
    {
        preview = Draft() is { } draft
            ? await Library.DraftPreviewAsync<RoomStylePreviewDto>(Part.Kind, draft, footprint)
            : null;
        StateHasChanged();
    }

    /// <summary>The one draft this kind is holding, named — what both the preview and the save post.</summary>
    private object? Draft(string? name = null) => Part.Kind.Slug switch
    {
        LibraryKinds.RoofsSlug => roof is null ? null : roof with { Name = name ?? draftName },
        LibraryKinds.StoreysSlug => storey is null ? null : storey with { Name = name ?? draftName },
        _ => porch is null ? null : porch with { Name = name ?? draftName },
    };

    private async Task Save()
    {
        if (string.IsNullOrWhiteSpace(draftName)) return;
        if (Draft(draftName.Trim()) is not { } request) { note = "Couldn't save the part. Try again."; return; }
        var saved = editingId is { } id
            ? await Library.UpdateAsync<PartSaved>(Part.Kind, id, request)
            : await Library.CreateAsync<PartSaved>(Part.Kind, request);
        if (saved is null) { note = "Couldn't save the part. Try again."; return; }
        note = editingId is null ? "Added to the library." : "Saved.";
        await OnSaved.InvokeAsync("saved");
        if (editingId is null) Nav.NavigateTo($"/library/{Part.Kind.Slug}/{saved.Id}");
        else editingId = saved.Id;
    }

    /// <summary>Save the draft as a new part under the name with <c>copy</c> after it, and open that — what a part the
    /// seed folder states is changed through.</summary>
    private async Task SaveAsCopy()
    {
        if (string.IsNullOrWhiteSpace(draftName)) return;
        if (Draft($"{draftName.Trim()} copy") is not { } request
            || await Library.CreateAsync<PartSaved>(Part.Kind, request) is not { } copy)
        {
            note = "Couldn't save a copy of the part. Try again.";
            return;
        }
        Nav.NavigateTo($"/library/{Part.Kind.Slug}/{copy.Id}");
    }

    /// <summary>The one field a save's answer is read for — the three part kinds each answer their own detail
    /// and only the new row's id is acted on.</summary>
    private sealed record PartSaved(long Id);

    /// <summary>Forget the open part. A part a house still binds is refused with the names of the buildings
    /// wearing it, since deleting it would silently change every one of them.</summary>
    private async Task Delete()
    {
        if (editingId is not { } id) return;
        if (await Library.DeleteAsync(Part.Kind, id) is { Deleted: false } refused)
        {
            var users = string.Join(", ", refused.BoundBy);
            note = refused.BoundBy.Count > 0
                ? $"Couldn't delete the part while {users} uses it. Unbind it there first."
                : "Couldn't delete the part. Try again.";
            return;
        }
        Nav.NavigateTo($"/library/{Part.Kind.Slug}");
    }

}
