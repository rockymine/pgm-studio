using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using PgmStudio.Client.Models;
using PgmStudio.Client.Components;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Client.Features.Configure;

using Ctx = AuthoringContext;

// Teams · protection step: draw the rectangle(s) over a spawn — a protection zone is a union of rectangles,
// listed flat (one row per rectangle, with the generated region name + an authored/orbit badge, like the
// Spawn-points step) and edited one at a time (the Build · Buildable-layer pattern). The first rect over a
// spawn fixes the authored spawn; further rects add to its zone. Authored rects carry a stable id and resize
// on the canvas; the confirmed symmetry orbits them onto the other teams as non-editable copies — those are
// also listed (read-only, "orbit" badge) so the union reads coherently. Writes each spawn's `protection` slice.
public partial class ProtectionStep
{
    [CascadingParameter] public ConfigureTool Wizard { get; set; } = default!;
    [Inject] private IJSRuntime JS { get; set; } = default!;

    // Key is the spawn's stem (SpawnNames), which tells a team's spawns apart.
    private sealed class Spawn { public string Team = "", Key = ""; public double X, Y, Z; }
    private sealed class ProtRect { public int Id; public double MinX, MinZ, MaxX, MaxZ; }   // an authored rect (stable id)
    // A list row: a rectangle (authored or orbit), its canvas region id, owning spawn's team, and the generated name.
    private sealed record Row(string RegionId, string Team, bool Authored, double MinX, double MinZ, double MaxX, double MaxZ, string Name);

    private readonly List<Ctx.Team> teams = new();
    private string? symMode; private double symCx, symCz;
    private readonly List<Spawn> spawns = new();
    private readonly List<ProtRect> authored = new();               // the authored spawn's rects (stable ids, editable)
    private readonly Dictionary<string, List<Rect>> ghosts = new(); // orbit copies per partner spawn key
    private readonly Dictionary<string, List<Rect>> stored = new(); // each other spawn's protection as loaded
    private string? authoredSpawn;
    private int nextId = 1;
    private string? selectedRegionId;
    private WorldCanvas? canvas;

    private string Slug => Wizard.Slug;
    private Ctx.Team? TeamOf(string id) => teams.FirstOrDefault(t => t.Id == id);
    private string Hex(string teamId) => GameColors.ChatHex(TeamOf(teamId)?.Color ?? "");
    private string TeamName(string id) => TeamOf(id)?.Name ?? id;
    private Spawn? SpawnOf(string? key) => spawns.FirstOrDefault(s => s.Key == key);
    private string? AuthoredTeam => SpawnOf(authoredSpawn)?.Team;

    // A spawn's name: its team's spawn, numbered from the team's second on.
    private string SpawnName(Spawn s)
    {
        var ordinal = spawns.Where(other => other.Team == s.Team).ToList().IndexOf(s) + 1;
        return ordinal <= 1 ? $"{TeamName(s.Team)} spawn" : $"{TeamName(s.Team)} spawn {ordinal}";
    }

    // The flat list: the authored spawn's rects (editable) then each other spawn's copies (read-only).
    private List<Row> Rows()
    {
        var rows = new List<Row>();
        for (var i = 0; i < authored.Count; i++)
        {
            var r = authored[i];
            rows.Add(new Row(RegionId(r.Id), AuthoredTeam ?? "", true, r.MinX, r.MinZ, r.MaxX, r.MaxZ, ZoneName(authoredSpawn, i, authored.Count)));
        }
        foreach (var kv in ghosts)
            for (var i = 0; i < kv.Value.Count; i++)
            {
                var r = kv.Value[i];
                rows.Add(new Row(GhostId(kv.Key, i), SpawnOf(kv.Key)?.Team ?? "", false, r.MinX, r.MinZ, r.MaxX, r.MaxZ, ZoneName(kv.Key, i, kv.Value.Count)));
            }
        return rows;
    }

    private Row? Selected => selectedRegionId is { } id ? Rows().FirstOrDefault(r => r.RegionId == id) : null;

    // A rectangle's name in the list: its spawn's protection, numbered where the zone has several.
    private string ZoneName(string? key, int i, int count)
    {
        var zone = SpawnOf(key) is { } spawn ? $"{SpawnName(spawn)} protection" : "Protection";
        return count <= 1 ? zone : $"{zone} {i + 1}";
    }

    protected override void OnInitialized() => LoadFromIntent();
    protected override async Task OnAfterRenderAsync(bool firstRender) => await JS.InvokeVoidAsync("studio.icons");

    private void LoadFromIntent()
    {
        teams.Clear();
        teams.AddRange(Ctx.LoadTeams(Wizard.Intent));
        if (Wizard.Intent["symmetry"] is JsonObject sym)
        {
            symMode = sym["mode"]?.GetValue<string>();
            symCx = D(sym, "centerX"); symCz = D(sym, "centerZ");
        }
        spawns.Clear(); authored.Clear(); ghosts.Clear(); stored.Clear(); authoredSpawn = null; nextId = 1; selectedRegionId = null;
        var entries = (Wizard.Intent["spawns"] as JsonArray)?.OfType<JsonObject>().ToList() ?? [];
        var stems = SpawnNames.Stems(entries.Select(entry => S(entry, "team")));
        foreach (var (s, key) in entries.Zip(stems))
        {
            var pt = s["point"] as JsonObject;
            spawns.Add(new Spawn { Team = S(s, "team"), Key = key, X = D(pt, "x"), Y = D(pt, "y"), Z = D(pt, "z") });
            var rects = ParseRects(s["protection"]).ToList();
            if (rects.Count == 0) continue;
            if (authoredSpawn is null)   // first spawn with protection = the authored side; its rects are editable
            {
                authoredSpawn = key;
                foreach (var r in rects) authored.Add(new ProtRect { Id = nextId++, MinX = r.MinX, MinZ = r.MinZ, MaxX = r.MaxX, MaxZ = r.MaxZ });
            }
            else ghosts[key] = stored[key] = rects;   // the rest are orbit copies, or a spawn of its own
        }
    }

    private Task OnCanvasReady() => PaintProtection();

    private async Task OnRectDrawn((double MinX, double MinZ, double MaxX, double MaxZ) r)
    {
        // the authored spawn is fixed once set; before that the rect must cover a spawn to pick it
        var key = authoredSpawn ?? spawns.FirstOrDefault(s => Covers(r, s.X, s.Z))?.Key;
        if (key is null) return;
        authoredSpawn = key;
        stored.Remove(key);
        var b = new ProtRect { Id = nextId++, MinX = Math.Round(r.MinX), MinZ = Math.Round(r.MinZ), MaxX = Math.Round(r.MaxX), MaxZ = Math.Round(r.MaxZ) };
        authored.Add(b);
        selectedRegionId = RegionId(b.Id);
        DeriveAndWrite();
        await PaintProtection();
        await SelectOnCanvas(selectedRegionId);
    }

    private async Task OnGeometrySaved((string Id, double MinX, double MinZ, double MaxX, double MaxZ) e)
    {
        if (AuthoredFromRegion(e.Id) is not { } b) return;   // only authored rects resize
        b.MinX = Math.Round(e.MinX); b.MinZ = Math.Round(e.MinZ); b.MaxX = Math.Round(e.MaxX); b.MaxZ = Math.Round(e.MaxZ);
        DeriveAndWrite();
        await PaintProtection();
        await SelectOnCanvas(e.Id);
    }

    private async Task OnCanvasSelect(string? id)
    {
        // the canvas reports authored rect ids (orbit copies aren't canvas-selectable); a marker/miss deselects
        if (AuthoredFromRegion(id) is { } b) { selectedRegionId = RegionId(b.Id); await SelectOnCanvas(selectedRegionId); }
        else { selectedRegionId = null; if (canvas is not null) await canvas.SetSelectionAsync(Array.Empty<string>()); StateHasChanged(); }
    }

    private async Task SelectRow(string regionId) { selectedRegionId = regionId; await SelectOnCanvas(regionId); }

    private async Task SelectOnCanvas(string regionId)
    {
        if (canvas is not null) await canvas.SetSelectionAsync(new[] { regionId });
        StateHasChanged();
    }

    private async Task Remove(string regionId)
    {
        if (AuthoredFromRegion(regionId) is not { } b) return;   // only authored rects are removable
        authored.Remove(b);
        if (selectedRegionId == regionId) selectedRegionId = null;
        if (authored.Count == 0) authoredSpawn = null;
        DeriveAndWrite();
        await PaintProtection();
    }

    // Recompute the orbit copies from the authored rects (point-aware) and persist every spawn's protection slice.
    // A spawn no copy reaches keeps the protection it was loaded with, so a team's further spawn keeps its own.
    private void DeriveAndWrite()
    {
        ghosts.Clear();
        if (authoredSpawn is not null && authored.Count > 0)
        {
            var primary = CoveringFirst(authoredSpawn);
            var anchors = spawns.Select(s => new OrbitAssignment.Anchor(s.Key, s.X, s.Z)).ToList();
            foreach (var set in OrbitAssignment.ByCoveredAnchorSet(primary, symMode, symCx, symCz, anchors))
                if (set.Id != authoredSpawn)
                    ghosts[set.Id] = set.Rects.Select(z => new Rect(z.MinX, z.MinZ, z.MaxX, z.MaxZ)).ToList();
        }
        foreach (var (key, rects) in stored)
            if (key != authoredSpawn) ghosts.TryAdd(key, rects);
        WriteProtection();
    }

    // The authored rects as bound tuples, with one covering the authored spawn first (the orbit key).
    private List<(double MinX, double MinZ, double MaxX, double MaxZ)> CoveringFirst(string key)
    {
        var list = authored.Select(r => (r.MinX, r.MinZ, r.MaxX, r.MaxZ)).ToList();
        var spawn = SpawnOf(key);
        if (spawn is null) return list;
        var i = list.FindIndex(r => Covers((r.MinX, r.MinZ, r.MaxX, r.MaxZ), spawn.X, spawn.Z));
        if (i > 0) { var p = list[i]; list.RemoveAt(i); list.Insert(0, p); }
        return list;
    }

    private static bool Covers((double MinX, double MinZ, double MaxX, double MaxZ) r, double x, double z)
        => x >= r.MinX && x <= r.MaxX && z >= r.MinZ && z <= r.MaxZ;

    private void WriteProtection()
    {
        // Only the protection union is this step's; the point, the yaw and the plan's `piece` / `iron` ride
        // through on the entry each spawn is rewritten onto (IntentSlice).
        var carry = IntentSlice.SpawnCarrier(Wizard.Intent);

        Wizard.Intent["spawns"] = new JsonArray(spawns.Select(s =>
        {
            IEnumerable<Rect> rects =
                s.Key == authoredSpawn ? authored.Select(r => new Rect(r.MinX, r.MinZ, r.MaxX, r.MaxZ))
                : ghosts.TryGetValue(s.Key, out var g) ? g
                : Enumerable.Empty<Rect>();
            var o = carry(s.Key);
            o["team"] = s.Team;
            o["point"] = new JsonObject { ["x"] = s.X, ["y"] = s.Y, ["z"] = s.Z };
            o["protection"] = new JsonArray(rects.Select(RectNode).ToArray());
            return (JsonNode)o;
        }).ToArray());
        Wizard.MarkDirty();
    }

    private static JsonNode RectNode(Rect r) => new JsonObject { ["minX"] = r.MinX, ["minZ"] = r.MinZ, ["maxX"] = r.MaxX, ["maxZ"] = r.MaxZ };

    // Spawn point markers (authored spawn brighter) + the authored rects (editable) + the orbit copies (ghosts).
    private async Task PaintProtection()
    {
        if (canvas is null) return;
        var markers = spawns.Select(s => (object)new
        {
            id = s.Key, type = "point", marker = true, primary = s.Key == authoredSpawn,
            color = Hex(s.Team), label = SpawnName(s),
            bounds = new { min_x = s.X - 0.5, min_z = s.Z - 0.5, max_x = s.X + 0.5, max_z = s.Z + 0.5 },
        });
        var authoredNodes = authored.Select(r => (object)new
        {
            id = RegionId(r.Id), type = "rectangle", label = ZoneName(authoredSpawn, 0, 1),
            color = Hex(AuthoredTeam ?? ""),
            bounds = new { min_x = r.MinX, min_z = r.MinZ, max_x = r.MaxX, max_z = r.MaxZ },
        });
        var ghostNodes = ghosts.SelectMany(kv => kv.Value.Select((r, i) => (object)new
        {
            id = GhostId(kv.Key, i), type = "rectangle", ghost = true,
            label = ZoneName(kv.Key, 0, 1), color = Hex(SpawnOf(kv.Key)?.Team ?? ""),
            bounds = new { min_x = r.MinX, min_z = r.MinZ, max_x = r.MaxX, max_z = r.MaxZ },
        }));
        await canvas.SetAuthorRegionsAsync(markers.Concat(authoredNodes).Concat(ghostNodes));
    }

    private static string RegionId(int id) => $"prot-{id}";
    private static string GhostId(string team, int i) => $"prot-ghost-{team}-{i}";
    private ProtRect? AuthoredFromRegion(string? regionId)
        => regionId is { } s && s.StartsWith("prot-") && !s.StartsWith("prot-ghost-") && int.TryParse(s[5..], out var id)
            ? authored.FirstOrDefault(r => r.Id == id) : null;

    // protection is a JSON array of {minX,minZ,maxX,maxZ}; tolerate a legacy single object too.
    private static IEnumerable<Rect> ParseRects(JsonNode? node) => node switch
    {
        JsonArray arr => arr.OfType<JsonObject>().Select(RectOf),
        JsonObject obj => new[] { RectOf(obj) },
        _ => Enumerable.Empty<Rect>(),
    };
    private static Rect RectOf(JsonObject r) => new(D(r, "minX"), D(r, "minZ"), D(r, "maxX"), D(r, "maxZ"));

    private static string S(JsonObject? o, string k) => o?[k]?.GetValue<string>() ?? "";
    private static double D(JsonObject? o, string k)
    {
        if (o?[k] is JsonValue v) { if (v.TryGetValue(out double d)) return d; if (v.TryGetValue(out int i)) return i; }
        return 0;
    }
}
