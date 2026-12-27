using System.Text.Json.Nodes;
using PgmStudio.Client.Models;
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
    // Key is the spawn's stem (SpawnNames), which tells a team's spawns apart.
    private sealed class Spawn { public string Team = "", Key = ""; public double X, Y, Z; }

    private readonly List<Spawn> spawns = new();
    private readonly Dictionary<string, List<Rectangle>> stored = new();

    private Spawn? SpawnOf(string? key) => spawns.FirstOrDefault(s => s.Key == key);
    private string TeamOfSpawn(string key) => SpawnOf(key)?.Team ?? "";

    private string? AuthoredSpawn => authored.FirstOrDefault()?.Owner;

    protected override string Word => "prot";
    protected override string ColorOf(string owner) => TeamHex(TeamOfSpawn(owner));

    protected override IReadOnlyList<OrbitAssignment.Anchor> Anchors() =>
        [.. spawns.Select(s => new OrbitAssignment.Anchor(s.Key, s.X, s.Z))];

    // A spawn's name: its team's spawn, numbered from the team's second on.
    private string SpawnName(Spawn s)
    {
        var ordinal = spawns.Where(other => other.Team == s.Team).ToList().IndexOf(s) + 1;
        return ordinal <= 1 ? $"{TeamName(s.Team)} spawn" : $"{TeamName(s.Team)} spawn {ordinal}";
    }

    protected override string NameOf(string owner, int index, int count)
    {
        var zone = SpawnOf(owner) is { } spawn ? $"{SpawnName(spawn)} protection" : "Protection";
        return count <= 1 ? zone : $"{zone} {index + 1}";
    }

    protected override void OnInitialized()
    {
        base.OnInitialized();
        var entries = (Wizard.Intent["spawns"] as JsonArray)?.OfType<JsonObject>().ToList() ?? [];
        var stems = SpawnNames.Stems(entries.Select(entry => Ctx.S(entry, "team")));
        foreach (var (s, key) in entries.Zip(stems))
        {
            var pt = s["point"] as JsonObject;
            spawns.Add(new Spawn { Team = Ctx.S(s, "team"), Key = key, X = Ctx.D(pt, "x"), Y = Ctx.D(pt, "y"), Z = Ctx.D(pt, "z") });
            var rects = Ctx.BoundsOf(s["protection"]);
            if (rects.Count == 0) continue;
            if (AuthoredSpawn is null) foreach (var rect in rects) Draw(key, rect);
            else ghosts[key] = stored[key] = rects;
        }
    }

    protected override string? OwnerOf(Rectangle drawn) => AuthoredSpawn ?? spawns.FirstOrDefault(s => drawn.Contains(s.X, s.Z))?.Key;

    // A spawn no copy reaches keeps the protection it was loaded with, so a team's further spawn keeps its own.
    protected override void Write()
    {
        if (Wizard.Intent["starts"] is not null) return;
        if (AuthoredSpawn is { } drawnSpawn) stored.Remove(drawnSpawn);
        foreach (var (key, rects) in stored) ghosts.TryAdd(key, rects);

        // Only the protection union is this step's; the point, the yaw and the plan's `piece` / `iron` ride
        // through on the entry each spawn is rewritten onto (IntentSlice).
        var carry = IntentSlice.SpawnCarrier(Wizard.Intent);

        Wizard.Intent["spawns"] = new JsonArray(spawns.Select(s =>
        {
            var o = carry(s.Key);
            o["team"] = s.Team;
            o["point"] = new JsonObject { ["x"] = s.X, ["y"] = s.Y, ["z"] = s.Z };
            o["protection"] = Ctx.RegionOver(o["protection"], s.Key == AuthoredSpawn ? DrawnOf(s.Key) : ghosts.GetValueOrDefault(s.Key) ?? []);
            return (JsonNode)o;
        }).ToArray());
        Wizard.MarkDirty();
    }

    protected override IEnumerable<object> Markers() =>
        spawns.Select(s => CanvasShapes.Marker(s.Key, s.X, s.Z, ColorOf(s.Key), SpawnName(s), s.Key == AuthoredSpawn));
}
