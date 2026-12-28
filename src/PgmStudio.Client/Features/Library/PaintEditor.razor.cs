using System.Text.Json;
using Microsoft.AspNetCore.Components;
using PgmStudio.Client.Components;
using PgmStudio.Client.Features.Sketch;
using PgmStudio.Contracts;
using PgmStudio.Vocabulary;

namespace PgmStudio.Client.Features.Library;

/// <summary>The editor of a list of paint rules: a theme drawn on a sample plateau, or the paint of a house drawn on one.</summary>
public partial class PaintEditor
{
    [Parameter, EditorRequired] public LibraryKind Kind { get; set; } = LibraryKinds.Themes;
    [Parameter, EditorRequired] public string Entry { get; set; } = "";
    [Parameter] public EventCallback<string?> OnSaved { get; set; }
    [Parameter] public EventCallback<string> OnName { get; set; }

    private const string ListPart = "\n";

    private IReadOnlyList<HouseStyleSummary> forms = [];

    private string? rules;
    private long shownOn;
    private string footprint = HouseFootprints.Default;
    private long? editingId;
    private bool seeded;
    private string draftName = "";
    private string selected = ListPart;
    private string? note;
    private string? loaded;
    private TurnablePreviewDto? house;
    private ThemePreviewDto? ground;

    private bool OnHouse => Kind == LibraryKinds.HousePaints;

    private PaintSubject Subject => OnHouse ? PaintSubject.House : PaintSubject.Theme;

    private IReadOnlyList<SelectOption> Forms => [.. forms.Select(form => new SelectOption(form.Id.ToString(), form.Name))];

    private IReadOnlyList<EditorPart> Outline =>
    [
        new(ListPart, "Paint rules", "layers", Badge: SketchPaintRuleSet.Parse(rules).Count.ToString()),
        .. SketchPaintRuleSet.Parse(rules).Select(rule => new EditorPart(SketchPaintRuleSet.IdOf(rule), SketchPaintRuleSet.NameOf(rule), "paintbrush",
            Badge: SketchPaintRuleSet.IsOff(rule) ? "Off" : null, Depth: 1)),
    ];

    private string Footnote => !OnHouse ? "Shown on a sample plateau" : $"Shown on {forms.FirstOrDefault(form => form.Id == shownOn)?.Name ?? "a sample house"}";

    protected override async Task OnParametersSetAsync()
    {
        if (loaded == $"{Kind.Slug}/{Entry}") return;
        loaded = $"{Kind.Slug}/{Entry}";
        (note, selected) = (null, ListPart);
        if (OnHouse && forms.Count == 0) forms = await Library.ListAsync<HouseStyleSummary>(LibraryKinds.Houses);
        if (long.TryParse(Entry, out var id)) await Load(id);
        else (editingId, seeded, draftName, rules) = (null, false, "", OnHouse ? "[]" : SketchPaintRuleSet.NewTheme);
        shownOn = forms.FirstOrDefault(form => form.Name == draftName)?.Id ?? 0;
        await OnName.InvokeAsync(draftName);
        await Preview();
    }

    private async Task Load(long id)
    {
        if (await Library.GetAsync<PaintDetail>(Kind, id) is not { } row)
        {
            (note, rules) = ($"Couldn't load the {Kind.One}. Reload the page to try again.", null);
            return;
        }
        (editingId, seeded, draftName, rules) = (row.Id, row.Seeded, row.Name, row.Paint.GetRawText());
    }

    private async Task SetName(string name)
    {
        draftName = name;
        await OnName.InvokeAsync(name);
    }

    private async Task<string?> Take(string edited)
    {
        rules = edited;
        if (selected != ListPart && SketchPaintRuleSet.Parse(edited).All(rule => SketchPaintRuleSet.IdOf(rule) != selected)) selected = ListPart;
        await Preview();
        return null;
    }

    private Task ShowOn(string form)
    {
        shownOn = long.TryParse(form, out var id) ? id : 0;
        return Preview();
    }

    private Task SetFootprint(string id)
    {
        footprint = id;
        return Preview();
    }

    private async Task Preview()
    {
        var form = forms.FirstOrDefault(form => form.Id == shownOn);
        (house, ground) = (null, null);
        if (rules is not null && !OnHouse) ground = await Library.ThemePreviewAsync(TerrainLibraryClient.ThemeOf(rules));
        else if (rules is not null) house = await Library.DraftPreviewAsync<TurnablePreviewDto>(LibraryKinds.Houses,
            new HousePreviewRequest(form is null ? null : JsonSerializer.Deserialize<JsonElement>(form.Style), Stated), footprint);
        StateHasChanged();
    }

    private JsonElement Stated => JsonSerializer.Deserialize<JsonElement>(rules!);

    private async Task Save()
    {
        if (rules is null || string.IsNullOrWhiteSpace(draftName)) return;
        var request = new PaintSaveRequest(draftName.Trim(), Stated);
        var saved = editingId is { } id
            ? await Library.UpdateAsync<PaintDetail>(Kind, id, request)
            : await Library.CreateAsync<PaintDetail>(Kind, request);
        if (saved is null) { note = $"Couldn't save the {Kind.One}. Try again."; return; }
        note = editingId is null ? "Added to the library." : "Saved.";
        await OnSaved.InvokeAsync("saved");
        if (editingId is null) Nav.NavigateTo($"/library/{Kind.Slug}/{saved.Id}");
    }

    private async Task SaveAsCopy()
    {
        if (rules is null) return;
        if (await Library.CreateAsync<PaintDetail>(Kind, new PaintSaveRequest($"{draftName.Trim()} copy", Stated)) is not { } copy)
        {
            note = $"Couldn't save a copy of the {Kind.One}. Try again.";
            return;
        }
        Nav.NavigateTo($"/library/{Kind.Slug}/{copy.Id}");
    }

    private async Task Delete()
    {
        if (editingId is not { } id) return;
        if (!await Library.DeleteAsync(Kind, id)) { note = $"Couldn't delete the {Kind.One}. Try again."; return; }
        Nav.NavigateTo($"/library/{Kind.Slug}");
    }
}
