using PgmStudio.Contracts;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using PgmStudio.Client.Models;
using PgmStudio.Client.Components;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Client.Features.Configure;

using Ctx = AuthoringContext;

/// <summary>The spawn step: team spawns with their symmetry copies, or starting points where everyone plays alone.</summary>
public partial class SpawnStep
{
    // Sidebar/inspector icon for a spawn — the canonical point icon, kept in sync with the region tree.
    private static readonly string PointIcon = RegionNode.Icon("point");

    [CascadingParameter] public ConfigureTool Wizard { get; set; } = default!;
    [Inject] private HttpClient Http { get; set; } = default!;
    [Inject] private IJSRuntime JS { get; set; } = default!;

    // Key is the spawn's stem (SpawnNames), which tells a team's spawns apart; the observer's is ObserverId.
    private sealed class Spawn { public string Team = "", Key = ""; public double X, Y, Z, Yaw; public bool Authored; }

    private readonly List<Ctx.Team> teams = new();
    private readonly Dictionary<string, string> islandTeams = new();   // island id → team id
    private Fold? stated;
    private List<IslandDto> islands = new();
    private readonly List<Spawn> spawns = new();
    private Spawn? observer;        // the <default> (observer/spectator) spawn — always present, editable like a team spawn
    private string? selectedKey;
    private WorldCanvas? canvas;

    // Sentinel "team" id for the observer so it reuses the team-spawn selection/marker/inspector path.
    private const string ObserverId = "__observer__";
    private const string ObserverHex = "#e2e8f0";   // neutral (spectator) marker colour

    private const string StartTeam = "__start__";
    private const string StartHex = "#facc15";

    private bool Alone => Wizard.Intent["starts"] is JsonArray;
    private static bool IsStart(Spawn s) => s.Team == StartTeam;

    private string Slug => Wizard.Slug;
    private Spawn? Selected => selectedKey == ObserverId ? observer : spawns.FirstOrDefault(s => s.Key == selectedKey);
    private static bool IsObserver(Spawn s) => s.Team == ObserverId;
    private Ctx.Team? TeamOf(string id) => teams.FirstOrDefault(t => t.Id == id);
    private string Hex(string teamId) => teamId switch
    {
        ObserverId => ObserverHex,
        StartTeam => StartHex,
        _ => GameColors.ChatHex(TeamOf(teamId)?.Color ?? ""),
    };
    private string TeamName(string id) => id == ObserverId ? "Observer" : TeamOf(id)?.Name ?? id;

    protected override async Task OnInitializedAsync()
    {
        LoadFromIntent();
        islands = await Ctx.LoadIslandsAsync(Http, Slug);
        await EnsureObserverDefault();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
        => await JS.InvokeVoidAsync("studio.icons");

    private void LoadFromIntent()
    {
        teams.Clear();
        teams.AddRange(Ctx.LoadTeams(Wizard.Intent));
        islandTeams.Clear();
        foreach (var (island, team) in Ctx.LoadIslandTeams(Wizard.Intent)) islandTeams[island] = team;
        stated = Ctx.FoldOf(Wizard.Intent);
        spawns.Clear();
        if (Wizard.Intent[Alone ? "starts" : "spawns"] is JsonArray sp)
            foreach (var s in sp.OfType<JsonObject>())
            {
                var pt = s["point"] as JsonObject;
                spawns.Add(new Spawn { Team = Alone ? StartTeam : Ctx.S(s, "team"), Authored = Alone, X = Ctx.D(pt, "x"), Y = Ctx.D(pt, "y"), Z = Ctx.D(pt, "z"), Yaw = Ctx.D(s, "yaw") });
            }
        Rekey();
        if (spawns.Count > 0) spawns[0].Authored = true;   // the placed one (heuristic on reload)
        observer = null;
        if (Wizard.Intent["observer"] is JsonObject ob && ob["point"] is JsonObject opt)
            observer = new Spawn { Team = ObserverId, Key = ObserverId, X = Ctx.D(opt, "x"), Y = Ctx.D(opt, "y"), Z = Ctx.D(opt, "z"), Yaw = Ctx.D(ob, "yaw") };
        selectedKey = spawns.FirstOrDefault()?.Key;
    }

    // Each spawn's stem, a team's spawns numbered in the order they are listed.
    private void Rekey()
    {
        if (Alone)
        {
            for (var i = 0; i < spawns.Count; i++) spawns[i].Key = $"start-{i + 1}";
            return;
        }
        foreach (var (spawn, stem) in spawns.Zip(SpawnNames.Stems(spawns.Select(s => s.Team)))) spawn.Key = stem;
    }

    // Every PGM map needs a <default> spawn; show one immediately (defaulting to the map middle) so the
    // author can edit it like a team spawn instead of leaving observers to fall in at 0,0,0.
    private async Task EnsureObserverDefault()
    {
        if (observer is not null) return;
        var (mx, mz) = MapMiddle();
        double x = Ctx.Snap(mx), z = Ctx.Snap(mz);
        // Seat the default observer on the terrain at the map middle (falling back to the first team spawn's
        // height, else world-bottom) instead of dropping it at Y=0.
        double y = await StandingYAsync(x, z) is { } f ? f : (spawns.FirstOrDefault()?.Y ?? 0);
        observer = new Spawn { Team = ObserverId, Key = ObserverId, X = x, Y = y, Z = z };
        RecomputeObserverYaw();
    }

    private async Task OnCanvasReady() => await PaintSpawns();

    // Point tool → place the spawn on the clicked island's team + orbit-fill the rest (island-aware).
    private async Task OnPointPick((double X, double Z) p)
    {
        double x = Ctx.Snap(p.X), z = Ctx.Snap(p.Z);
        // With the observer selected, the point tool relocates it (it has no orbit) rather than placing a team.
        if (selectedKey == ObserverId && observer is not null)
        {
            observer.X = x; observer.Z = z;
            if (await StandingYAsync(x, z) is { } oy) observer.Y = oy;   // seat on terrain, not world-bottom
            RecomputeObserverYaw();
            WriteIntent(); await PaintSpawns(); return;
        }
        if (Alone)
        {
            var added = new Spawn { Team = StartTeam, X = x, Z = z, Y = await StandingYAsync(x, z) ?? 0, Authored = true };
            var (mx, mz) = MapMiddle();
            added.Yaw = Math.Round(Heading.YawTo(x, z, mx, mz), 1);
            spawns.Add(added);
            Rekey();
            RecomputeObserverYaw();
            selectedKey = added.Key;
            WriteIntent(); await PaintSpawns(); return;
        }
        var team0 = Ctx.IslandTeamAt(x, z, islands, islandTeams) ?? Selected?.Team ?? teams.FirstOrDefault()?.Id;
        if (team0 is null) return;
        // Stand the spawn on the clicked column's terrain; the orbit shares it (symmetric terrain).
        var y = await StandingYAsync(x, z) ?? 0;
        PlaceAndOrbit(team0, x, z, y);
        selectedKey = spawns.FirstOrDefault(s => s.Authored)?.Key;
        WriteIntent();
        await PaintSpawns();
    }

    // Select tool → pick a spawn marker, whose id is the spawn's key; clicking empty (null) deselects.
    private void OnCanvasSelect(string? id) =>
        selectedKey = id == ObserverId && observer is not null ? ObserverId : spawns.FirstOrDefault(s => s.Key == id?.Split('~')[0])?.Key;

    private async Task RemoveStart(Spawn s)
    {
        spawns.Remove(s);
        Rekey();
        selectedKey = spawns.LastOrDefault()?.Key;
        RecomputeObserverYaw();
        WriteIntent();
        await PaintSpawns();
    }

    // Rebuild the spawn list from team0's authored point: drop it at (x,y,z) and orbit-fill the rest by the
    // confirmed symmetry, each orbit spawn reassigned by the island it lands in. The orbit sits on symmetric
    // terrain, so the whole group shares the authored Y. Resets the list.
    private void PlaceAndOrbit(string team0, double x, double z, double y = 0)
    {
        spawns.Clear();
        spawns.Add(new Spawn { Team = team0, X = x, Y = y, Z = z, Authored = true });
        var i0 = teams.FindIndex(t => t.Id == team0);
        var fold = stated ?? Fold.None;
        for (var k = 1; k < fold.Order && i0 >= 0; k++)
        {
            var (ox, oz) = fold.Point(x, z, k);
            ox = Ctx.Snap(ox); oz = Ctx.Snap(oz);
            var tk = Ctx.IslandTeamAt(ox, oz, islands, islandTeams) ?? teams[(i0 + k) % teams.Count].Id;
            if (spawns.All(s => s.Team != tk)) spawns.Add(new Spawn { Team = tk, X = ox, Y = y, Z = oz });
        }
        Rekey();
        RecomputeTeamYaws();       // each team looks at the map middle
        RecomputeObserverYaw();    // the observer re-aims at the (new) team-0 spawn
    }

    // The map middle a team spawn faces: the confirmed symmetry centre, else the islands' bounding-box
    // centre, else the spawn centroid, else the origin.
    private (double X, double Z) MapMiddle()
    {
        if (stated is not null) return (stated.CentreX, stated.CentreZ);
        var corners = islands.SelectMany(isl => isl.Ring()).Select(p => (p[0], p[1])).ToList();
        if (corners.Count > 0) return Rectangle.Around(corners).Centre;
        if (spawns.Count > 0) return (spawns.Average(s => s.X), spawns.Average(s => s.Z));
        return (0, 0);
    }

    // Auto-aim: team spawns look at the map middle; the observer looks at the authored (else first) team spawn.
    private void RecomputeTeamYaws()
    {
        var (mx, mz) = MapMiddle();
        foreach (var s in spawns) s.Yaw = Math.Round(Heading.YawTo(s.X, s.Z, mx, mz), 1);
    }

    private void RecomputeObserverYaw()
    {
        if (observer is null) return;
        var target = spawns.FirstOrDefault(s => s.Authored) ?? spawns.FirstOrDefault();
        observer.Yaw = target is null ? 0 : Math.Round(Heading.YawTo(observer.X, observer.Z, target.X, target.Z), 1);
    }

    // The Y a spawn stands at in a column — the topmost surface, since the author picked the column on the
    // top-down canvas. Null when the column is void.
    private Task<int?> StandingYAsync(double x, double z) => ColumnFloor.RestingYAsync(Http, Slug, x, z);

    // The Y a spawn already standing somewhere re-seats to when it moves across the ground: the floor at or
    // below the level it is leaving, so a spawn inside a building keeps its own storey.
    private Task<int?> SeatedYAsync(double x, double z, int refY) => ColumnFloor.RestingYAsync(Http, Slug, x, z, refY);

    private void SelectSpawn(string key) => selectedKey = key;

    // A spawn's name in the list: its team's spawn, numbered from the team's second on.
    private string SpawnName(Spawn s)
    {
        if (IsObserver(s)) return "Observer spawn";
        if (IsStart(s)) return $"Start {spawns.IndexOf(s) + 1}";
        var ordinal = spawns.Where(other => other.Team == s.Team).ToList().IndexOf(s) + 1;
        return ordinal <= 1 ? $"{TeamName(s.Team)} spawn" : $"{TeamName(s.Team)} spawn {ordinal}";
    }

    // A point RegionNode for the SliceView mini side-view — it reads x/y/z + Type.
    // The id carries x/z so moving the spawn re-points the slice at its new column (Y drags don't, by design).
    private RegionNode SpawnNode(Spawn s) => new()
    {
        Id = $"{s.Key}@{s.X},{s.Z}", Type = "point",
        Coords = new() { ["x"] = s.X, ["y"] = s.Y, ["z"] = s.Z },
    };

    // Drag on the side-view → set the spawn's Y. Team spawns' orbit partners sit on symmetric terrain, so
    // they share the same height (propagate across the group); the observer owns its own Y.
    private void SetY(Spawn s, int y)
    {
        if (IsObserver(s)) DropObserverHeight();
        if (IsObserver(s) || IsStart(s)) s.Y = y;
        else foreach (var sp in spawns) sp.Y = y;
        WriteIntent();
    }

    private void DropObserverHeight() => (Wizard.Intent["observer"] as JsonObject)?.Remove("height");

    /// <summary>Write one coordinate of a placed spawn. A move across the ground <b>re-seats</b> it on the
    /// column it lands in, the way the point tool places one: a spawn that keeps the height of the column it
    /// left stands inside the terrain it moved onto. The search is anchored at the spawn's current level
    /// rather than the column's top, because this moves a spawn that already stands somewhere — a spawn in a
    /// building finds its own floor and not the roof over it. A Y typed here is the author's and is left
    /// alone.</summary>
    private async Task SetCoord(Spawn s, string axis, double v)
    {
        // Read before the move: it is the level the spawn is leaving that says which floor it is looking for.
        var refY = Column.AxisHolding(s.Y);

        if (IsObserver(s))
        {
            if (axis == "y") DropObserverHeight();
            switch (axis) { case "x": s.X = v; break; case "z": s.Z = v; break; case "y": s.Y = v; break; case "yaw": s.Yaw = v; break; }
            if (axis is "x" or "z")
            {
                if (await SeatedYAsync(s.X, s.Z, refY) is { } observerY) s.Y = observerY;   // the observer owns its own height
                RecomputeObserverYaw();   // moving it re-aims at the team spawn (manual yaw edits stick)
            }
            WriteIntent();
            await PaintSpawns();
            return;
        }
        if (IsStart(s))
        {
            switch (axis) { case "x": s.X = v; break; case "z": s.Z = v; break; case "y": s.Y = v; break; case "yaw": s.Yaw = v; break; }
            if (axis is "x" or "z")
            {
                if (await SeatedYAsync(s.X, s.Z, refY) is { } startY) s.Y = startY;
                var (mx, mz) = MapMiddle();
                s.Yaw = Math.Round(Heading.YawTo(s.X, s.Z, mx, mz), 1);
                RecomputeObserverYaw();
            }
            WriteIntent();
            await PaintSpawns();
            return;
        }
        switch (axis)
        {
            case "x": s.X = v; break;
            case "z": s.Z = v; break;
            case "yaw": s.Yaw = v; break;
            case "y": foreach (var sp in spawns) sp.Y = v; break;   // orbit partners share terrain height
        }
        // Orbit partners sit on symmetric terrain and share one height, so the column this spawn landed in
        // is the height all of them take — which is what PlaceAndOrbit hands out when the point tool places
        // the authored spawn, and what the group takes directly when an orbit copy is the one nudged.
        if (axis is "x" or "z" && await SeatedYAsync(s.X, s.Z, refY) is { } seated)
            foreach (var sp in spawns) sp.Y = seated;
        // Moving the authored spawn re-derives the symmetric orbit (and all yaws); an orbit spawn nudged on
        // its own just re-aims itself + the observer. A manual yaw edit is left untouched.
        if (s.Authored && axis is "x" or "z") { PlaceAndOrbit(s.Team, s.X, s.Z, s.Y); selectedKey = s.Key; }
        else if (axis is "x" or "z")
        {
            var (mx, mz) = MapMiddle();
            s.Yaw = Math.Round(Heading.YawTo(s.X, s.Z, mx, mz), 1);
            RecomputeObserverYaw();
        }
        WriteIntent();
        await PaintSpawns();
    }

    private void WriteIntent()
    {
        // This step owns a spawn's point and yaw and nothing else. Its protection rects belong to the
        // Protection step, and its `piece` / `iron` to the plan compiler — so each spawn is rewritten onto the
        // entry it replaces rather than built from scratch (IntentSlice), a team's n-th spawn onto its n-th entry.
        var carry = IntentSlice.SpawnCarrier(Wizard.Intent);

        if (Alone)
            Wizard.Intent["starts"] = new JsonArray(spawns.Select(s => (JsonNode)new JsonObject
            {
                ["point"] = new JsonObject { ["x"] = s.X, ["y"] = s.Y, ["z"] = s.Z },
                ["yaw"] = s.Yaw,
            }).ToArray());
        else
            Wizard.Intent["spawns"] = new JsonArray(spawns.Select(s =>
            {
                var o = carry(s.Key);
                o["team"] = s.Team;
                o["point"] = new JsonObject { ["x"] = s.X, ["y"] = s.Y, ["z"] = s.Z };
                o["yaw"] = s.Yaw;
                return (JsonNode)o;
            }).ToArray());
        if (observer is { } o)
        {
            var stated = Wizard.Intent["observer"] as JsonObject ?? [];
            stated["point"] = new JsonObject { ["x"] = o.X, ["y"] = o.Y, ["z"] = o.Z };
            stated["yaw"] = o.Yaw;
            Wizard.Intent["observer"] = stated.DeepClone();
        }
        Wizard.MarkDirty();
    }

    // Render the spawns as point dummy regions (a marker each — authored brighter), selectable by the
    // normal canvas hit-test (id the spawn's key); a 1-block footprint at the spawn point.
    private async Task PaintSpawns()
    {
        if (canvas is null) return;
        var markers = spawns.Select(s => Marker(s, s.Authored)).ToList();
        if (Alone && stated is not null)
            foreach (var s in spawns)
                for (var k = 1; k < stated.Order; k++)
                {
                    var (x, z) = stated.Point(s.X, s.Z, k);
                    markers.Add(CanvasShapes.Marker($"{s.Key}~{k}", Ctx.Snap(x), Ctx.Snap(z), StartHex, $"{SpawnName(s)} copy", false));
                }
        if (observer is { } o) markers.Add(Marker(o, primary: true));   // the observer always shows bright
        await canvas.SetAuthorRegionsAsync(markers);
    }

    private object Marker(Spawn s, bool primary) => CanvasShapes.Marker(s.Key, s.X, s.Z, Hex(s.Team), SpawnName(s), primary);
}
