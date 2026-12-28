using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Components;
using PgmStudio.Client.Components;
using PgmStudio.Contracts;
using PgmStudio.Vocabulary;

namespace PgmStudio.Client.Features.Library;

/// <summary>The editor of a house form: what is drawn, what is previewed and what is saved are one document.</summary>
public partial class HouseEditor
{
    [Parameter, EditorRequired] public string Entry { get; set; } = "";
    [Parameter] public EventCallback<string?> OnSaved { get; set; }
    [Parameter] public EventCallback<string> OnName { get; set; }

    private const string FoundationPart = "foundation", StoreyPart = "storey", RoofPart = "roof", PorchPart = "porch", DoorPart = "doorway";

    private const string DepthField = "depth", FootingField = "footing", BeamsField = "beams", StoreysField = "storeys", ClearField = "clear",
        PostsField = "posts", BaysField = "bays", HeadField = "head", OpenField = "open", FromField = "from", ToField = "to", WindowsField = "windows",
        BorderField = "border", InlayField = "inlay", FormField = "form", PitchField = "pitch", LaidField = "laid", OverhangField = "overhang",
        RidgeCapField = "ridgeCap", RidgeSlabField = "ridgeSlab", HoleField = "hole", GableWindowsField = "gableWindows", PorchField = "porch",
        InsetField = "inset", EdgeField = "edge", RailField = "rail", DoorField = "door", HeightField = "height", WidthField = "width", FillField = "fill";

    private const string Stairs = "stairs";

    private static readonly IReadOnlyList<(string Id, string Title)> LaidWays = [("blocks", "Whole blocks"), (Stairs, "Stairs"), ("slabs", "Slabs")];

    private static readonly IReadOnlyList<SelectOption> DoorHeadFormOptions = [.. DoorHeadForms.All.Select(head => new SelectOption(head.Id, head.Name))];

    private static readonly IReadOnlyList<SelectOption> DoorHeadFillOptions = [.. DoorHeadFills.All.Select(fill => new SelectOption(fill.Id, fill.Name))];

    private IReadOnlyList<DoorOptionDto> doors = [];

    private JsonObject? form;
    private string footprint = HouseFootprints.Default;
    private long? editingId;
    /// <summary>Whether the seed folder states the open row, which the studio refuses to change or delete.</summary>
    private bool seeded;
    private string draftName = "";
    private string selected = FoundationPart;
    private string? note;
    private string? loaded;
    private TurnablePreviewDto? preview;

    private IReadOnlyList<SelectOption> Doors => [.. doors.Select(door => new SelectOption(door.Slug, door.Label))];

    private JsonObject Foundation => Child(form!, FoundationPart);
    private JsonObject Roof => Child(form!, RoofPart);
    private JsonObject Doorway => Child(form!, DoorPart);
    private JsonObject DoorHead => Child(Doorway, HeadField);
    private JsonArray Storeys => form![StoreysField] as JsonArray ?? [];
    private bool Sloped => RoofForms.Canonical(Word(Roof, FormField)) != RoofForms.Flat;

    private static string StoreyId(int level) => $"{StoreyPart}-{level}";

    private int PickedLevel => Enumerable.Range(0, Storeys.Count).Where(level => StoreyId(level) == selected).DefaultIfEmpty(-1).First();
    private JsonObject? PickedStorey => PickedLevel is >= 0 and var level ? Storeys[level] as JsonObject : null;

    private IReadOnlyList<EditorPart> Outline => form is null ? [] :
    [
        new(FoundationPart, "Foundation", "layers", Badge: $"{Number(Foundation, DepthField)} deep"),
        .. Storeys.OfType<JsonObject>().Select((storey, level) => new EditorPart(StoreyId(level), $"Storey {level + 1}", "brick-wall",
            Badge: $"{Number(storey, ClearField)} clear")),
        new(RoofPart, "Roof", "house", Badge: RoofForms.Name(Word(Roof, FormField))),
        new(PorchPart, "Porch", "door-open", Badge: form[PorchField] is JsonObject porch ? PorchEdges.Name(Word(porch, EdgeField)) : "None"),
        new(DoorPart, "Doorway", "door-open", Badge: doors.FirstOrDefault(door => door.Slug == Word(Doorway, DoorField))?.Label),
    ];

    private string Footnote => form is null ? ""
        : $"{Storeys.Count} storey{(Storeys.Count == 1 ? "" : "s")} · {RoofForms.Name(Word(Roof, FormField)).ToLowerInvariant()} roof · door {Number(Doorway, HeightField)} tall";

    protected override async Task OnInitializedAsync() => doors = await Library.RoomDoorsAsync();

    protected override async Task OnParametersSetAsync()
    {
        if (loaded == Entry) return;
        loaded = Entry;
        (note, selected) = (null, FoundationPart);
        if (long.TryParse(Entry, out var id)) await Load(id);
        else (editingId, seeded, draftName, footprint, form) = (null, false, "", HouseFootprints.Default, Started());
        await OnName.InvokeAsync(draftName);
        await Preview();
    }

    private async Task Load(long id)
    {
        if (await Library.GetAsync<HouseStyleDetail>(LibraryKinds.Houses, id) is not { } row)
        {
            (note, form) = ("Couldn't load the house. Reload the page to try again.", null);
            return;
        }
        (editingId, seeded, draftName, footprint) = (row.Id, row.Seeded, row.Name, HouseFootprints.Canonical(row.Footprint));
        form = JsonObject.Create(row.Style);
    }

    private async Task SetName(string name)
    {
        draftName = name;
        await OnName.InvokeAsync(name);
    }

    private Task Pick(string part)
    {
        selected = part;
        return Preview();
    }

    private Task SetFootprint(string id)
    {
        footprint = id;
        return Preview();
    }

    private static JsonObject Started() => new()
    {
        [FoundationPart] = new JsonObject { [DepthField] = 1, [FootingField] = false },
        [StoreysField] = new JsonArray(StartedStorey()),
        [RoofPart] = new JsonObject
        {
            [FormField] = RoofForms.Gable, [PitchField] = 1, [LaidField] = Stairs, [OverhangField] = 1, [RidgeCapField] = false, [RidgeSlabField] = true,
            [HoleField] = false, [GableWindowsField] = StartedWindows(WindowForms.None),
        },
        [BeamsField] = 0,
        [DoorPart] = new JsonObject
        {
            [DoorField] = "air", [HeightField] = 3,
            [HeadField] = new JsonObject { [FormField] = DoorHeadForms.None, [FillField] = DoorHeadFills.UpperSlab },
        },
    };

    private static JsonObject StartedStorey() => new()
    {
        [ClearField] = 4, [PostsField] = true, [BaysField] = 0, [HeadField] = false, [WindowsField] = StartedWindows(WindowForms.Pane),
        [BorderField] = 0, [InlayField] = 0,
    };

    private static JsonObject StartedWindows(string form) => new() { [FormField] = form, ["sill"] = 2, [WidthField] = 2, [HeightField] = 2, ["spacing"] = 3 };

    private static JsonObject StartedPorch() => new() { [DepthField] = 2, [InsetField] = 0, [RoofPart] = RoofForms.Gable, [RailField] = true };

    private static JsonObject Child(JsonObject owner, string field)
    {
        if (owner[field] is JsonObject child) return child;
        var added = new JsonObject();
        owner[field] = added;
        return added;
    }

    private static double? Number(JsonObject part, string field) => part[field]?.GetValue<int>();

    private static bool Flag(JsonObject part, string field) => part[field]?.GetValue<bool>() ?? false;

    private static string? Word(JsonObject part, string field) => part[field]?.GetValue<string>();

    private Task Set(JsonObject part, string field, JsonNode? value)
    {
        part.SetOrRemove(field, value);
        return Preview();
    }

    private Task SetOpen(JsonObject storey, bool open) => Set(storey, OpenField, open ? new JsonObject { [FromField] = 3, [ToField] = 3 } : null);

    private Task SetPorch(bool on) => Set(form!, PorchField, on ? StartedPorch() : null);

    private Task AddStorey()
    {
        var level = PickedLevel + 1;
        Storeys.Insert(level, PickedStorey!.DeepClone());
        return Pick(StoreyId(level));
    }

    private Task RemoveStorey()
    {
        var level = PickedLevel;
        Storeys.RemoveAt(level);
        return Pick(StoreyId(Math.Max(0, level - 1)));
    }

    private string? CutPart => selected == FoundationPart ? RoomParts.Floor : selected == RoofPart ? RoomParts.Roof : PickedLevel >= 0 ? RoomParts.Wall : null;

    protected override async Task Preview()
    {
        preview = form is null ? null
            : await Library.DraftPreviewAsync<TurnablePreviewDto>(LibraryKinds.Houses, new HousePreviewRequest(Stated), footprint, CutPart);
        StateHasChanged();
    }

    private JsonElement Stated => JsonSerializer.SerializeToElement(form);

    private HouseStyleSaveRequest Draft(string name) => new(name, Stated, footprint);

    private async Task Save()
    {
        if (form is null || string.IsNullOrWhiteSpace(draftName)) return;
        var request = Draft(draftName.Trim());
        var saved = editingId is { } id
            ? await Library.UpdateAsync<HouseStyleDetail>(LibraryKinds.Houses, id, request)
            : await Library.CreateAsync<HouseStyleDetail>(LibraryKinds.Houses, request);
        if (saved is null) { note = "Couldn't save the house. Try again."; return; }
        note = editingId is null ? "Added to the library." : "Saved.";
        await OnSaved.InvokeAsync("saved");
        if (editingId is null) Nav.NavigateTo($"/library/{LibraryKinds.HousesSlug}/{saved.Id}");
    }

    private async Task SaveAsCopy()
    {
        if (form is null) return;
        if (await Library.CreateAsync<HouseStyleDetail>(LibraryKinds.Houses, Draft($"{draftName.Trim()} copy")) is not { } copy)
        {
            note = "Couldn't save a copy of the house. Try again.";
            return;
        }
        Nav.NavigateTo($"/library/{LibraryKinds.HousesSlug}/{copy.Id}");
    }

    private async Task Delete()
    {
        if (editingId is not { } id) return;
        if (await Library.DeleteAsync(LibraryKinds.Houses, id) is { Deleted: false }) { note = "Couldn't delete the house. Try again."; return; }
        Nav.NavigateTo($"/library/{LibraryKinds.HousesSlug}");
    }
}
