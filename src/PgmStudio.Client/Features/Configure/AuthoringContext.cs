using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using PgmStudio.Client.Components;
using PgmStudio.Contracts;
using PgmStudio.Geom;

namespace PgmStudio.Client.Features.Configure;

/// <summary>
/// The map context every Configure step reads before it edits its own slice: the teams, the confirmed
/// symmetry, the islands and which team each belongs to, plus the position helpers that follow from them.
/// None of it is specific to one objective — a core step needs the same teams and the same orbit a wool
/// step does — so it lives here rather than in any one objective's authoring helper.
/// </summary>
public static class AuthoringContext
{
    /// <summary>One team, as the <b>intent</b> states it — the three fields every step that draws a team
    /// reads.</summary>
    public sealed class Team { public string Id = ""; public string Name = ""; public string Color = ""; }

    /// <summary>The note under every objective's defending-team picker, one wording for a wool, a monument, a core
    /// and a flag.</summary>
    public const string DefendingTeamNote = "The other teams attack it.";

    /// <summary>The sentence a step's description ends with where what is drawn is copied to the other teams.</summary>
    public const string SymmetryCopies = "Every other team gets a symmetry copy.";

    /// <summary>What a symmetry copy says under it: which entry to edit instead.</summary>
    public static string CopyOf(string source) => $"Edit {source} to change this symmetry copy.";

    /// <summary>The teams an intent states, in the order it states them. Nine steps read them and every one
    /// reads them here: a step walking the document itself is a second reader free to disagree about what a
    /// missing field means.</summary>
    public static List<Team> LoadTeams(JsonObject intent)
    {
        var teams = new List<Team>();
        if (intent["teams"] is JsonArray arr)
            foreach (var t in arr.OfType<JsonObject>())
                teams.Add(new Team { Id = S(t, "id"), Name = S(t, "name"), Color = S(t, "color") });
        return teams;
    }

    /// <summary>A team's name, or its id where it has no name.</summary>
    public static string TeamName(IEnumerable<Team> teams, string id) =>
        teams.FirstOrDefault(team => team.Id == id)?.Name is { Length: > 0 } name ? name : id;

    /// <summary>The teams as a team picker offers them: the id it writes, under the team's name.</summary>
    public static IReadOnlyList<SelectOption> TeamOptions(IEnumerable<Team> teams)
        => [.. teams.Select(team => new SelectOption(team.Id, team.Name))];

    /// <summary>The id a team of this colour is called by. One derivation, so a team added and a team
    /// recoloured cannot mint it differently.</summary>
    public static string TeamId(string color) => color.Replace(' ', '-') + "-team";

    /// <summary>Rename a team across the whole intent: every <c>team</c> and <c>owner</c> a slice states,
    /// wherever it is nested, plus the island map's values. Two key names carry a team id — a spawn's and a
    /// monument's <c>team</c>, a wool's and a core's <c>owner</c> — so the walk names those rather than the
    /// slices holding them, and a slice added later is carried without being listed here.</summary>
    public static void RenameTeam(JsonObject intent, string from, string to)
    {
        if (from == to || from.Length == 0 || to.Length == 0) return;
        Walk(intent);

        if (intent["islandTeams"] is JsonObject islands)
            foreach (var (island, team) in islands.ToList())
                if (team?.GetValue<string>() == from) islands[island] = to;

        void Walk(JsonNode? node)
        {
            switch (node)
            {
                case JsonObject o:
                    foreach (var (key, value) in o.ToList())
                    {
                        if (key is "team" or "owner" && value?.GetValueKind() == JsonValueKind.String
                            && value.GetValue<string>() == from) o[key] = to;
                        else Walk(value);
                    }
                    break;
                case JsonArray a:
                    foreach (var item in a) Walk(item);
                    break;
            }
        }
    }

    /// <summary>The symmetry an intent states, or null where it states none.</summary>
    public static Fold? FoldOf(JsonObject intent) => intent["symmetry"] is JsonObject stated
        ? new Fold(FoldModes.OfWord(S(stated, "mode")) ?? FoldMode.None, D(stated, "centerX"), D(stated, "centerZ"))
        : null;

    /// <summary>The corners of each ring a region of the intent states.</summary>
    public static List<List<(double X, double Z)>> RingsOf(JsonNode? region) =>
        [.. ((region as JsonArray)?.OfType<JsonObject>() ?? []).Select(ring => ((ring["points"] as JsonArray)?.OfType<JsonArray>() ?? [])
            .Select(corner => (corner[0]!.GetValue<double>(), corner[1]!.GetValue<double>())).ToList()).Where(ring => ring.Count >= 3)];

    /// <summary>The rectangle round each ring a region of the intent states.</summary>
    public static List<Rectangle> BoundsOf(JsonNode? region) => [.. RingsOf(region).Select(Rectangle.Around)];

    /// <summary>The region of <paramref name="rects"/> as the intent states it, keeping each ring of <paramref name="stored"/> a rectangle still bounds.</summary>
    public static JsonArray RegionOver(JsonNode? stored, IEnumerable<Rectangle> rects)
    {
        var kept = RingsOf(stored);
        return [.. rects.Select(rect => (JsonNode)new JsonObject
        {
            ["points"] = Points(kept.FirstOrDefault(ring => Rectangle.Around(ring) == rect) ?? CornersOf(rect)),
        })];
    }

    /// <summary>The corners of a rectangle, from the low one round.</summary>
    public static List<(double X, double Z)> CornersOf(Rectangle rect) =>
        [(rect.MinX, rect.MinZ), (rect.MaxX, rect.MinZ), (rect.MaxX, rect.MaxZ), (rect.MinX, rect.MaxZ)];

    /// <summary>A ring's corners as the intent states them.</summary>
    public static JsonArray Points(IEnumerable<(double X, double Z)> ring) =>
        [.. ring.Select(corner => (JsonNode)new JsonArray(corner.X, corner.Z))];

    public static Dictionary<string, string> LoadIslandTeams(JsonObject intent)
    {
        var map = new Dictionary<string, string>();
        if (intent["islandTeams"] is JsonObject it)
            foreach (var kv in it)
                if (kv.Value?.GetValue<string>() is { Length: > 0 } v) map[kv.Key] = v;
        return map;
    }

    /// <summary>The map's landmasses, as <c>GET /map/{slug}/islands</c> answers them. A map with no scan
    /// data answers none rather than failing, which is the state every step here starts in.</summary>
    public static async Task<List<IslandDto>> LoadIslandsAsync(HttpClient http, string slug)
    {
        try { return await http.GetFromJsonAsync<List<IslandDto>>($"api/map/{slug}/islands") ?? []; }
        catch { return []; }
    }

    /// <summary>The map's landmasses, the one with the most ground first.</summary>
    public static async Task<List<IslandDto>> LargestIslandsAsync(HttpClient http, string slug) =>
        [.. (await LoadIslandsAsync(http, slug)).OrderByDescending(island => island.BlockCount)];

    /// <summary>The blocks a rectangle drawn on the canvas covers, at least one on each axis.</summary>
    public static ColumnRect DrawnBlocks(double minX, double minZ, double maxX, double maxZ)
    {
        var (firstX, lastX) = RegionSpan.Blocks(minX, maxX);
        var (firstZ, lastZ) = RegionSpan.Blocks(minZ, maxZ);
        return ColumnRect.FromLast(firstX, firstZ, Math.Max(firstX, lastX), Math.Max(firstZ, lastZ));
    }

    /// <summary>The smallest rect round the islands with <paramref name="pad"/> columns on every side.</summary>
    public static ColumnRect MapBox(List<IslandDto> islands, int pad = 16)
    {
        var bounded = islands.Where(i => i.Bounds.Count >= 4).ToList();
        if (bounded.Count == 0) return ColumnRect.FromLast(-256, -256, 256, 256);
        return ColumnRect.FromLast(bounded.Min(i => i.Bounds[0]), bounded.Min(i => i.Bounds[1]),
            bounded.Max(i => i.Bounds[2]), bounded.Max(i => i.Bounds[3])).Grown(pad);
    }

    /// <summary>The team owning the island that contains (x,z), or null when (x,z) is off every tagged island.</summary>
    public static string? IslandTeamAt(double x, double z, List<IslandDto> islands, Dictionary<string, string> islandTeams)
    {
        foreach (var isl in islands)
            if (Polygon.PointInRing(x, z, isl.Ring()) && islandTeams.TryGetValue(isl.Id.ToString(), out var t)) return t;
        return null;
    }

    /// <summary>An island's outer ring, in the <c>[x, z]</c> pairs the canvas and the point tests read. A
    /// scan that wrote no polygon answers an empty ring, which contains nothing.</summary>
    public static IReadOnlyList<IReadOnlyList<double>> Ring(this IslandDto island)
        => island.Polygon?.Coordinates is { Count: > 0 } rings ? rings[0] : [];

    /// <summary>An island's middle, east–west. The stored maxima are inclusive whole blocks, so the middle
    /// of the ground it covers is half a block past their mean.</summary>
    public static double CentreX(this IslandDto island)
        => island.Bounds.Count >= 4 ? (island.Bounds[0] + island.Bounds[2] + 1) / 2.0 : 0;

    /// <summary>An island's middle, north–south.</summary>
    public static double CentreZ(this IslandDto island)
        => island.Bounds.Count >= 4 ? (island.Bounds[1] + island.Bounds[3] + 1) / 2.0 : 0;

    /// <summary>Block-centre snap (matches the spawn step): integer block + 0.5.</summary>
    public static double Snap(double v) => Math.Floor(v) + 0.5;

    internal static string S(JsonObject? o, string k) => o?[k]?.GetValue<string>() ?? "";

    internal static double D(JsonObject? o, string k)
    {
        if (o?[k] is JsonValue v) { if (v.TryGetValue(out double d)) return d; if (v.TryGetValue(out int i)) return i; }
        return 0;
    }

    internal static int I(JsonObject? o, string k, int fallback = 0)
    {
        if (o?[k] is JsonValue v) { if (v.TryGetValue(out int i)) return i; if (v.TryGetValue(out double d)) return (int)Math.Round(d); }
        return fallback;
    }

    internal static bool B(JsonObject? o, string k)
        => o?[k] is JsonValue v && v.TryGetValue(out bool b) && b;
}
