using System.Text.Json;
using Microsoft.AspNetCore.Components;
using PgmStudio.Client.Components;
using PgmStudio.Client.Features.Sketch;
using PgmStudio.Contracts;
using PgmStudio.Vocabulary;

namespace PgmStudio.Client.Features.Library;

/// <summary>The editor of a house paint: its rules, drawn on a form of the library.</summary>
public partial class HousePaintEditor
{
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
    private TurnablePreviewDto? preview;

    private IReadOnlyList<SelectOption> Forms => [.. forms.Select(form => new SelectOption(form.Id.ToString(), form.Name))];

    private IReadOnlyList<EditorPart> Outline =>
    [
        new(ListPart, "Paint rules", "layers", Badge: SketchPaintRuleSet.Parse(rules).Count.ToString()),
        .. SketchPaintRuleSet.Parse(rules).Select(rule => new EditorPart(SketchPaintRuleSet.IdOf(rule), SketchPaintRuleSet.NameOf(rule), "paintbrush",
            Badge: SketchPaintRuleSet.IsOff(rule) ? "Off" : null, Depth: 1)),
    ];

    private string Footnote => $"Shown on {forms.FirstOrDefault(form => form.Id == shownOn)?.Name ?? "a sample house"}";

    protected override async Task OnParametersSetAsync()
    {
        if (loaded == Entry) return;
        loaded = Entry;
        (note, selected) = (null, ListPart);
        if (forms.Count == 0) forms = await Library.ListAsync<HouseStyleSummary>(LibraryKinds.Houses);
        if (long.TryParse(Entry, out var id)) await Load(id);
        else (editingId, seeded, draftName, rules) = (null, false, "", "[]");
        shownOn = forms.FirstOrDefault(form => form.Name == draftName)?.Id ?? 0;
        await OnName.InvokeAsync(draftName);
        await Preview();
    }

    private async Task Load(long id)
    {
        if (await Library.GetAsync<HousePaintDetail>(LibraryKinds.HousePaints, id) is not { } row)
        {
            (note, rules) = ("Couldn't load the house paint. Reload the page to try again.", null);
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
        preview = rules is null ? null : await Library.DraftPreviewAsync<TurnablePreviewDto>(LibraryKinds.Houses,
            new HousePreviewRequest(form is null ? null : JsonSerializer.Deserialize<JsonElement>(form.Style), Stated), footprint);
        StateHasChanged();
    }

    private JsonElement Stated => JsonSerializer.Deserialize<JsonElement>(rules!);

    private async Task Save()
    {
        if (rules is null || string.IsNullOrWhiteSpace(draftName)) return;
        var request = new HousePaintSaveRequest(draftName.Trim(), Stated);
        var saved = editingId is { } id
            ? await Library.UpdateAsync<HousePaintDetail>(LibraryKinds.HousePaints, id, request)
            : await Library.CreateAsync<HousePaintDetail>(LibraryKinds.HousePaints, request);
        if (saved is null) { note = "Couldn't save the house paint. Try again."; return; }
        note = editingId is null ? "Added to the library." : "Saved.";
        await OnSaved.InvokeAsync("saved");
        if (editingId is null) Nav.NavigateTo($"/library/{LibraryKinds.HousePaintsSlug}/{saved.Id}");
    }

    private async Task SaveAsCopy()
    {
        if (rules is null) return;
        if (await Library.CreateAsync<HousePaintDetail>(LibraryKinds.HousePaints, new HousePaintSaveRequest($"{draftName.Trim()} copy", Stated)) is not { } copy)
        {
            note = "Couldn't save a copy of the house paint. Try again.";
            return;
        }
        Nav.NavigateTo($"/library/{LibraryKinds.HousePaintsSlug}/{copy.Id}");
    }

    private async Task Delete()
    {
        if (editingId is not { } id) return;
        if (await Library.DeleteAsync(LibraryKinds.HousePaints, id) is { Deleted: false }) { note = "Couldn't delete the house paint. Try again."; return; }
        Nav.NavigateTo($"/library/{LibraryKinds.HousePaintsSlug}");
    }
}
