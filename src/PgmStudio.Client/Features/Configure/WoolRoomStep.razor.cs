using PgmStudio.Client.Models;
using PgmStudio.Geom;

namespace PgmStudio.Client.Features.Configure;

using W = WoolAuthoring;

// Wools · room step: draw the rectangle(s) a wool lives in. A room is a union of rectangles, listed flat
// (one row per rectangle, with the generated region name + an authored/orbit badge, like the Spawn-points
// step) and edited one at a time (the Build · Buildable-layer pattern). Drawing over a wool's source
// starts/targets that wool; further rects add to the selected rect's wool. Authored rects carry a stable id
// and resize on the canvas; the confirmed symmetry orbits them onto the partner wools as non-editable copies,
// which are also listed (read-only, "orbit" badge). The right panel shows coordinates.
public partial class WoolRoomStep
{
    private List<W.Wool> wools = new();
    private string anchorTeam = "";

    private bool IsAuthored(W.Wool w) => w.Owner == anchorTeam;
    private W.Wool? WoolOf(string color) => wools.FirstOrDefault(w => w.Color == color);
    private string OwnerSlug(string color) => WoolOf(color) is { Owner: { Length: > 0 } o } ? o : "owner";

    protected override string Word => "room";
    protected override string ColorOf(string owner) => W.Hex(owner);

    protected override IReadOnlyList<OrbitAssignment.Anchor> Anchors() =>
        [.. wools.Select(w => new OrbitAssignment.Anchor(w.Color, w.SpawnX, w.SpawnZ))];

    protected override string NameOf(string owner, int index, int count) =>
        count <= 1 ? $"{W.Name(owner)} wool room" : $"{W.Name(owner)} wool room {index + 1}";

    protected override void OnInitialized()
    {
        base.OnInitialized();
        anchorTeam = teams.FirstOrDefault()?.Id ?? "";
        wools = W.ParseWools(Wizard.Intent);
        foreach (var w in wools)
            if (IsAuthored(w)) foreach (var room in w.Rooms) Draw(w.Color, room);
            else if (w.Rooms.Count > 0) ghosts[w.Color] = w.Rooms.ToList();
    }

    protected override string? OwnerOf(Rectangle drawn) =>
        wools.FirstOrDefault(w => IsAuthored(w) && drawn.Contains(w.SpawnX, w.SpawnZ))?.Color ?? DrawnUnder(selectedRegionId)?.Owner;

    protected override void Write()
    {
        foreach (var w in wools)
            w.Rooms = IsAuthored(w) ? [.. DrawnOf(w.Color)] : [.. ghosts.GetValueOrDefault(w.Color) ?? []];
        W.WriteWools(Wizard.Intent, wools);
        Wizard.MarkDirty();
    }

    protected override IEnumerable<object> Markers() =>
        wools.Select(w => CanvasShapes.Marker($"wool-src-{w.Color}", w.SpawnX, w.SpawnZ, W.Hex(w.Color), $"{W.Name(w.Color)} wool", primary: false));
}
