using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using PgmStudio.Client.Models;
using PgmStudio.Geom;

namespace PgmStudio.Client.Features.Configure;

using Ctx = AuthoringContext;

/// <summary>A step that draws a zone as a union of rectangles round a spawn or a wool, copied to the other sides
/// by the symmetry.</summary>
public abstract class DrawnZoneStep : ComponentBase
{
    [CascadingParameter] public ConfigureTool Wizard { get; set; } = default!;
    [Inject] private IJSRuntime JS { get; set; } = default!;

    /// <summary>A drawn rectangle, with the key of the spawn or wool it belongs to.</summary>
    protected sealed class DrawnRect { public int Id; public string Owner = ""; public Rectangle Bounds; }

    /// <summary>One row of the list: a drawn rectangle or a symmetry copy.</summary>
    protected sealed record Row(string RegionId, string Owner, bool Authored, Rectangle Bounds, string Name);

    protected readonly List<Ctx.Team> teams = new();
    protected readonly List<DrawnRect> authored = new();
    /// <summary>The symmetry copies, by the owner they belong to.</summary>
    protected readonly Dictionary<string, List<Rectangle>> ghosts = new();
    protected string? selectedRegionId;
    protected WorldCanvas? canvas;
    private Fold fold = Fold.None;
    private int nextId = 1;

    protected string Slug => Wizard.Slug;
    private Ctx.Team? TeamOf(string id) => teams.FirstOrDefault(t => t.Id == id);
    protected string TeamName(string id) => TeamOf(id)?.Name ?? id;
    protected string TeamHex(string id) => GameColors.ChatHex(TeamOf(id)?.Color ?? "");

    /// <summary>What a rectangle's id on the canvas begins with.</summary>
    protected abstract string Word { get; }

    /// <summary>The points a zone may be drawn round, each under the key of its spawn or wool.</summary>
    protected abstract IReadOnlyList<OrbitAssignment.Anchor> Anchors();

    /// <summary>The key a newly drawn rectangle belongs to, or null where it belongs to none.</summary>
    protected abstract string? OwnerOf(Rectangle drawn);

    /// <summary>A rectangle's name in the list, numbered where its zone has several.</summary>
    protected abstract string NameOf(string owner, int index, int count);

    /// <summary>The colour an owner's rectangles are drawn in.</summary>
    protected abstract string ColorOf(string owner);

    /// <summary>The markers drawn under the rectangles.</summary>
    protected abstract IEnumerable<object> Markers();

    /// <summary>Writes the drawn rectangles and their copies into the intent.</summary>
    protected abstract void Write();

    protected override void OnInitialized()
    {
        teams.AddRange(Ctx.LoadTeams(Wizard.Intent));
        fold = Ctx.FoldOf(Wizard.Intent) ?? Fold.None;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender) => await JS.InvokeVoidAsync("studio.icons");

    /// <summary>Takes a rectangle into the editable list.</summary>
    protected DrawnRect Draw(string owner, Rectangle bounds)
    {
        var rect = new DrawnRect { Id = nextId++, Owner = owner, Bounds = bounds };
        authored.Add(rect);
        return rect;
    }

    /// <summary>The drawn rectangles of one owner.</summary>
    protected IEnumerable<Rectangle> DrawnOf(string owner) => authored.Where(rect => rect.Owner == owner).Select(rect => rect.Bounds);

    /// <summary>The drawn rectangles, then the copies of every other side.</summary>
    protected List<Row> Rows()
    {
        var rows = new List<Row>();
        foreach (var zone in authored.GroupBy(rect => rect.Owner))
            rows.AddRange(zone.Select((rect, i) => new Row(RegionId(rect.Id), zone.Key, true, rect.Bounds, NameOf(zone.Key, i, zone.Count()))));
        foreach (var (owner, rects) in ghosts)
            rows.AddRange(rects.Select((rect, i) => new Row(GhostId(owner, i), owner, false, rect, NameOf(owner, i, rects.Count))));
        return rows;
    }

    protected Row? Selected => selectedRegionId is { } id ? Rows().FirstOrDefault(row => row.RegionId == id) : null;

    protected Task OnCanvasReady() => Paint();

    protected async Task OnRectDrawn((double MinX, double MinZ, double MaxX, double MaxZ) drawn)
    {
        var bounds = new Rectangle(drawn.MinX, drawn.MinZ, drawn.MaxX, drawn.MaxZ);
        if (OwnerOf(bounds) is not { } owner) return;
        selectedRegionId = RegionId(Draw(owner, bounds.Rounded()).Id);
        DeriveAndWrite();
        await Paint();
        await SelectOnCanvas(selectedRegionId);
    }

    protected async Task OnGeometrySaved((string Id, double MinX, double MinZ, double MaxX, double MaxZ) saved)
    {
        if (DrawnUnder(saved.Id) is not { } rect) return;
        rect.Bounds = new Rectangle(saved.MinX, saved.MinZ, saved.MaxX, saved.MaxZ).Rounded();
        DeriveAndWrite();
        await Paint();
        await SelectOnCanvas(saved.Id);
    }

    protected async Task OnCanvasSelect(string? id)
    {
        if (DrawnUnder(id) is { } rect) { selectedRegionId = RegionId(rect.Id); await SelectOnCanvas(selectedRegionId); }
        else { selectedRegionId = null; if (canvas is not null) await canvas.SetSelectionAsync(Array.Empty<string>()); StateHasChanged(); }
    }

    protected async Task SelectRow(string regionId) { selectedRegionId = regionId; await SelectOnCanvas(regionId); }

    private async Task SelectOnCanvas(string regionId)
    {
        if (canvas is not null) await canvas.SetSelectionAsync(new[] { regionId });
        StateHasChanged();
    }

    protected async Task Remove(string regionId)
    {
        if (DrawnUnder(regionId) is not { } rect) return;
        authored.Remove(rect);
        if (selectedRegionId == regionId) selectedRegionId = null;
        DeriveAndWrite();
        await Paint();
    }

    private void DeriveAndWrite()
    {
        ghosts.Clear();
        var anchors = Anchors();
        foreach (var zone in authored.GroupBy(rect => rect.Owner))
        {
            if (anchors.FirstOrDefault(anchor => anchor.Id == zone.Key) is not { Id: not null } own) continue;
            foreach (var set in OrbitAssignment.ByCoveredAnchorSet(CoveringFirst(zone, own), fold, anchors))
                if (set.Id != zone.Key) ghosts[set.Id] = set.Rects;
        }
        Write();
    }

    private static List<Rectangle> CoveringFirst(IEnumerable<DrawnRect> zone, OrbitAssignment.Anchor anchor)
    {
        var rects = zone.Select(rect => rect.Bounds).ToList();
        var covering = rects.FindIndex(rect => rect.Contains(anchor.X, anchor.Z));
        if (covering > 0) { var first = rects[covering]; rects.RemoveAt(covering); rects.Insert(0, first); }
        return rects;
    }

    private async Task Paint()
    {
        if (canvas is null) return;
        var drawn = authored.Select(rect =>
            CanvasShapes.Zone(RegionId(rect.Id), rect.Bounds, ColorOf(rect.Owner), NameOf(rect.Owner, 0, 1), ghost: false));
        var copies = ghosts.SelectMany(zone => zone.Value.Select((rect, i) =>
            CanvasShapes.Zone(GhostId(zone.Key, i), rect, ColorOf(zone.Key), NameOf(zone.Key, 0, 1), ghost: true)));
        await canvas.SetAuthorRegionsAsync(Markers().Concat(drawn).Concat(copies));
    }

    private string RegionId(int id) => $"{Word}-{id}";
    private string GhostId(string owner, int i) => $"{Word}-ghost-{owner}-{i}";

    /// <summary>The drawn rectangle under a canvas region id, or null for a copy, a marker or none.</summary>
    protected DrawnRect? DrawnUnder(string? regionId) => authored.FirstOrDefault(rect => RegionId(rect.Id) == regionId);
}
