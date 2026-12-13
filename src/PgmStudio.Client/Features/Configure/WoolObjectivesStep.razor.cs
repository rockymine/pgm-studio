using PgmStudio.Contracts;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using PgmStudio.Client.Models;
using PgmStudio.Client.Components;

namespace PgmStudio.Client.Features.Configure;

using W = WoolAuthoring;
using Ctx = AuthoringContext;
using PgmStudio.Geom;

// Wools · objectives step. On entry the world is scanned: signed monuments ("Place the X Wool here!")
// name the objective colours and give each capturing team (the island the monument sits on) → the wool's
// owner is the complement; the physical wool clusters give each objective's source location. Physical wool
// NOT named by a monument (or sitting in a team's own spawn) is decorative and excluded by default. The
// author confirms/rejects, fixes an owner, recolours, or hand-adds a missing wool. Writes the wools slice
// (owner + colour + a seed spawn + the detected monuments); the later steps refine spawn/monuments/room.
public partial class WoolObjectivesStep
{
    [CascadingParameter] public ConfigureTool Wizard { get; set; } = default!;
    [Inject] private HttpClient Http { get; set; } = default!;
    [Inject] private IJSRuntime JS { get; set; } = default!;

    private sealed class Candidate
    {
        public string Color = "";
        public string Owner = "";
        public double X, Y, Z;          // source centroid (seeds the spawn step)
        public int Count;
        public bool Signed;
        public double Confidence;
        public string Evidence = "";
        public bool HasSource;          // a physical wool cluster was found
        public List<W.Monument> Monuments = new();
        public List<PgmRectangle> Rooms = new();   // the saved wool's rooms, which this step keeps and does not edit
        public bool Included;
        public string? ExcludeReason;   // why it's excluded by default (null when included)
    }

    private readonly List<Ctx.Team> teams = new();
    private string? symMode; private double symCx, symCz;
    private List<IslandDto> islands = new();
    private readonly Dictionary<string, string> islandTeams = new();
    private readonly Dictionary<string, PgmRectangle> protection = new();   // team → spawn-protection rect
    private readonly List<Candidate> candidates = new();
    private string? selectedColor;
    private bool loading = true;
    private WorldCanvas? canvas;

    private string Slug => Wizard.Slug;
    private Candidate? Selected => candidates.FirstOrDefault(c => c.Color == selectedColor);
    private Ctx.Team? TeamOf(string id) => teams.FirstOrDefault(t => t.Id == id);
    private string TeamName(string id) => TeamOf(id)?.Name ?? id;
    private int Included => candidates.Count(c => c.Included);

    protected override async Task OnInitializedAsync()
    {
        LoadContext();
        islands = await Ctx.LoadIslandsAsync(Http, Slug);
        await DetectAsync();
        Reconcile();
        loading = false;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
        => await JS.InvokeVoidAsync("studio.icons");

    private void LoadContext()
    {
        teams.Clear(); teams.AddRange(Ctx.LoadTeams(Wizard.Intent));
        (symMode, symCx, symCz) = Ctx.Sym(Wizard.Intent);
        foreach (var kv in Ctx.LoadIslandTeams(Wizard.Intent)) islandTeams[kv.Key] = kv.Value;
        protection.Clear();
        if (Wizard.Intent["spawns"] is JsonArray sp)
            foreach (var s in sp.OfType<JsonObject>())
                if (s["protection"] is JsonObject pr)
                    protection[Ctx.S(s, "team")] = new PgmRectangle(Ctx.D(pr, "minX"), Ctx.D(pr, "minZ"), Ctx.D(pr, "maxX"), Ctx.D(pr, "maxZ"));
    }

    // ── detection + combine (monuments authoritative, terrain wool = source/dedupe) ───────
    private async Task DetectAsync()
    {
        candidates.Clear();
        var (minX, minZ, maxX, maxZ) = Ctx.MapBox(islands);

        // monuments: signed "place the X wool here" → objective colour + capturing team (its island)
        var monByColor = new Dictionary<string, List<W.Monument>>();
        var signed = new HashSet<string>(); var conf = new Dictionary<string, double>(); var evid = new Dictionary<string, string>();
        try
        {
            var suggestions = await Http.GetFromJsonAsync<List<MonumentSuggestionDto>>(
                $"api/map/{Slug}/monument-suggestions?box={minX},0,{minZ},{maxX + 1},256,{maxZ + 1}&style=Any,Any,Any");
            foreach (var m in suggestions ?? [])
            {
                var color = W.NormColor(m.Color ?? "");
                if (color.Length == 0) continue;
                var cap = Ctx.IslandTeamAt(m.X, m.Z, islands, islandTeams) ?? "";
                monByColor.TryAdd(color, new());
                monByColor[color].Add(new W.Monument { Team = cap, X = m.X, Y = m.Y, Z = m.Z });
                if (m.Source == "sign") signed.Add(color);
                if (m.Confidence > conf.GetValueOrDefault(color))
                {
                    conf[color] = m.Confidence;
                    evid[color] = m.Evidence ?? "";
                }
            }
        }
        catch { /* no monuments gathered → terrain-only fallback below */ }

        // terrain wool: per colour, the source centroid (the room/pile) + the base (min) Y + a count
        var srcByColor = new Dictionary<string, (double x, double y, double z, int n, double minY)>();
        try
        {
            var body = new StringContent(
                new JsonObject { ["bounds"] = new JsonObject { ["min_x"] = minX, ["min_z"] = minZ, ["max_x"] = maxX, ["max_z"] = maxZ } }.ToJsonString(),
                Encoding.UTF8, "application/json");
            var resp = await Http.PostAsync($"api/map/{Slug}/wool-sources", body);
            if (resp.IsSuccessStatusCode)
            {
                var found = await resp.Content.ReadFromJsonAsync<WoolSourcesResponseDto>();
                    foreach (var c in found?.Colors ?? [])
                    {
                        var color = W.NormColor(c.Color);
                        if (c.Sources.Count == 0) continue;
                        double sx = 0, sy = 0, sz = 0, minY = double.MaxValue; int n = 0;
                        foreach (var s in c.Sources) { sx += s.X; sy += s.Y; sz += s.Z; minY = Math.Min(minY, s.Y); n++; }
                        srcByColor[color] = (sx / n, sy / n, sz / n, n, minY);
                    }
            }
        }
        catch { /* no scan → monument-only candidates */ }

        foreach (var color in monByColor.Keys.Union(srcByColor.Keys))
        {
            var mons = monByColor.GetValueOrDefault(color) ?? new();
            var hasSrc = srcByColor.TryGetValue(color, out var src);
            // owner: monument-complement (the team NOT capturing it) wins; else the source island
            var capturers = mons.Select(m => m.Team).Where(t => t.Length > 0).ToHashSet();
            var byComplement = teams.Select(t => t.Id).Where(t => !capturers.Contains(t)).ToList();
            var owner = byComplement.Count == 1 ? byComplement[0]
                : (hasSrc ? Ctx.IslandTeamAt(src.x, src.z, islands, islandTeams) : null) ?? "";

            var cand = new Candidate
            {
                Color = color, Owner = owner,
                X = hasSrc ? src.x : (mons.Count > 0 ? mons[0].X : 0),
                Y = hasSrc ? src.y : (mons.Count > 0 ? mons[0].Y : 0),
                Z = hasSrc ? src.z : (mons.Count > 0 ? mons[0].Z : 0),
                Count = hasSrc ? src.n : 0,
                Signed = signed.Contains(color),
                Confidence = conf.GetValueOrDefault(color),
                Evidence = evid.GetValueOrDefault(color, ""),
                HasSource = hasSrc,
                Monuments = mons,
            };

            // Seed the spawn Y onto the floor the wool rests on (the segment top at/below its base), not
            // the floating pile centroid — the author then fine-tunes it on the side-view.
            if (hasSrc)
                cand.Y = await RestingYAsync((int)Math.Round(cand.X), (int)Math.Round(cand.Z), (int)Math.Round(src.minY)) ?? cand.Y;

            // include rule: a monument-named colour is an objective; physical-only wool is decorative.
            if (mons.Count > 0) cand.Included = true;
            else { cand.Included = false; cand.ExcludeReason = "No wool monument names this wool."; }
            // a wool sitting in its owner's own spawn can't be captured → decorative
            if (cand.Owner.Length > 0 && protection.TryGetValue(cand.Owner, out var pz) && pz.Covers(cand.X, cand.Z))
            { cand.Included = false; cand.ExcludeReason = "It sits inside its owner's spawn."; }

            candidates.Add(cand);
        }
        candidates.Sort((a, b) => string.CompareOrdinal(a.Color, b.Color));
        selectedColor = candidates.FirstOrDefault(c => c.Included)?.Color ?? candidates.FirstOrDefault()?.Color;
    }

    // Reconcile detection with an already-saved slice (revisit): the saved wools are the included set, so
    // adopt their colour/owner and drop any auto-include that contradicts it. First visit (empty slice)
    // persists the auto-detected objectives so the slice exists and the phase can advance.
    // A saved wool is shown as it was saved, not as the world reads now: its defender, spawn, monuments and rooms
    // are the author's, and detection only proposes the colours nobody has saved yet. Writing back a detected
    // owner or an empty room list over a saved wool would undo what the later steps placed.
    private void Reconcile()
    {
        if (Wizard.Intent["wools"] is JsonArray arr && arr.Count > 0)
        {
            var saved = W.ParseWools(Wizard.Intent).ToDictionary(w => W.NormColor(w.Color));
            foreach (var c in candidates) c.Included = saved.ContainsKey(c.Color);
            foreach (var (color, w) in saved)
            {
                var c = candidates.FirstOrDefault(candidate => candidate.Color == color);
                if (c is null) candidates.Add(c = new Candidate { Color = color, Included = true });
                c.Owner = w.Owner;
                (c.X, c.Y, c.Z) = (w.SpawnX, w.SpawnY, w.SpawnZ);
                c.Monuments = [.. w.Monuments.Select(m => new W.Monument { Team = m.Team, X = m.X, Y = m.Y, Z = m.Z })];
                c.Rooms = [.. w.Rooms];
            }
            disagreements = ObjectiveTeams.Disagreements(Wizard.Intent, islands, islandTeams);
        }
        else PersistAndPaint();   // first visit — auto-confirm the detected objectives
    }

    /// <summary>What the saved objectives say against the islands' teams, as <see cref="ObjectiveTeams"/>
    /// reads it.</summary>
    private List<string> disagreements = new();

    private void ReassignFromIslands()
    {
        ObjectiveTeams.Reassign(Wizard.Intent, islands, islandTeams);
        Wizard.MarkDirty();
        candidates.Clear();
        _ = ReloadAsync();
    }

    private async Task ReloadAsync()
    {
        await DetectAsync();
        Reconcile();
        await Paint();
        StateHasChanged();
    }

    /// <summary>The teams that capture <paramref name="c"/>: every team but the one defending it.</summary>
    private IEnumerable<Ctx.Team> Capturers(Candidate c) => teams.Where(t => t.Id != c.Owner);

    private async Task OnCanvasReady() => await Paint();

    private void OnCanvasSelect(string? id)
    {
        if (id is { } s && s.StartsWith("wool-cand-")) selectedColor = s["wool-cand-".Length..];
    }

    private void Toggle(Candidate c)
    {
        c.Included = !c.Included;
        if (c.Included) c.ExcludeReason = null;
        selectedColor = c.Color;
        PersistAndPaint();
    }

    private void Select(Candidate c) => selectedColor = c.Color;

    // The defender is the one decision: every other team captures, so the monuments are re-teamed with it. A
    // monument takes the team of the island it stands on; on a two-team map one with no island team takes the one
    // team that captures; anything else is left without a team for the Monuments step to settle.
    private void SetOwner(Candidate c, string team)
    {
        c.Owner = team;
        var capturers = teams.Where(t => t.Id != team).Select(t => t.Id).ToList();
        var taken = new HashSet<string>();
        foreach (var m in c.Monuments)
        {
            var island = Ctx.IslandTeamAt(m.X, m.Z, islands, islandTeams);
            m.Team = island is not null && capturers.Contains(island) && taken.Add(island) ? island
                : capturers.Count == 1 && taken.Add(capturers[0]) ? capturers[0]
                : capturers.Contains(m.Team) && taken.Add(m.Team) ? m.Team
                : "";
        }
        PersistAndPaint();
    }

    private void SetColor(Candidate c, string color)
    {
        var norm = W.NormColor(color);
        if (candidates.Any(o => o != c && o.Color == norm)) return;   // colours are unique (the wool key)
        selectedColor = (c.Color = norm);
        PersistAndPaint();
    }

    /// <summary>The dyes a wool can still be added in — the sixteen minus the ones already claimed. A
    /// colour is the wool's key, so the offered set is exactly the set that can be added without
    /// colliding.</summary>
    private IReadOnlyList<GameColors.Color> AddableColors
    {
        get
        {
            var taken = candidates.Select(c => c.Color).ToHashSet();
            return [.. GameColors.DyeColors.Where(d => !taken.Contains(W.NormColor(d.Value)))];
        }
    }

    private void AddWool(string color)
    {
        var norm = W.NormColor(color);
        if (norm.Length == 0 || candidates.Any(c => c.Color == norm)) return;
        candidates.Add(new Candidate { Color = norm, Owner = teams.FirstOrDefault()?.Id ?? "", Included = true, HasSource = false });
        selectedColor = norm;
        PersistAndPaint();
    }

    private void Remove(Candidate c) { candidates.Remove(c); if (selectedColor == c.Color) selectedColor = null; PersistAndPaint(); }

    // ── persistence ──────────────────────────────────────────────────────────────────────
    private void PersistAndPaint() { WriteWools(); _ = Paint(); StateHasChanged(); }

    private void WriteWools()
    {
        var wools = candidates.Where(c => c.Included).GroupBy(c => c.Color).Select(g => g.First())   // colour is the key
            .Select(c => new W.Wool
            {
                Owner = c.Owner, Color = c.Color,
                SpawnX = c.X, SpawnY = c.Y, SpawnZ = c.Z, Rooms = [.. c.Rooms],
                Monuments = c.Monuments.Select(m => new W.Monument { Team = m.Team, X = m.X, Y = m.Y, Z = m.Z }).ToList(),
            }).ToList();
        W.WriteWools(Wizard.Intent, wools);
        Wizard.MarkDirty();
    }

    private async Task Paint()
    {
        if (canvas is null) return;
        await canvas.SetAuthorRegionsAsync(candidates.Select(c => (object)new
        {
            id = $"wool-cand-{c.Color}",
            type = "point",
            marker = true,
            primary = c.Included,
            color = W.Hex(c.Color),
            label = $"{W.Name(c.Color)} wool{(c.Included ? "" : ", excluded")}",
            bounds = new { min_x = c.X - 0.5, min_z = c.Z - 0.5, max_x = c.X + 0.5, max_z = c.Z + 0.5 },
        }));
    }

    // The Y the wool rests at: one block above the floor under its detected pile (refY = the pile's base, so
    // an elevated wool room finds its own floor rather than a roof above it). Null when the column is void.
    private Task<int?> RestingYAsync(int x, int z, int refY) => ColumnFloor.RestingYAsync(Http, Slug, x, z, refY);

}
