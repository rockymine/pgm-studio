using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;

namespace PgmStudio.Export;

/// <summary>The islands of a footprint, numbered as the map's stored islands are, and the team that owns each.</summary>
public static class TeamTerritory
{
    /// <summary>The sentinel for land owned by no team. Neutral is the same as unassigned — the better word.</summary>
    public const string Neutral = "neutral";

    /// <summary>Per island number, the owning team or <see cref="Neutral"/>: a stored owner, else a spawn's team, else a wool's owner.</summary>
    public static Dictionary<string, string> Assign(IEnumerable<(int X, int Z)> footprint, MapIntent intent)
        => Ownership(footprint, intent).IslandTeams;

    /// <summary>A <c>cell → team-colour damage</c> function (0–15 nibble, -1 = neutral) for the terrain
    /// painter, from the resolved ownership — one decomposition, read straight through.</summary>
    public static Func<int, int, int> DamageAt(IEnumerable<(int X, int Z)> footprint, MapIntent intent)
    {
        var (cellToId, islandTeams, _) = Ownership(footprint, intent);
        var damageByTeam = (intent.Teams ?? []).ToDictionary(t => t.Id, t => WoolColors.DamageOf(t.Color));
        return (x, z) => cellToId.TryGetValue((x, z), out var id)
            && islandTeams.TryGetValue(id.ToString(), out var team)
            && damageByTeam.TryGetValue(team, out var dmg) ? dmg : -1;
    }

    /// <summary>A <c>layer, cell → team-colour damage</c> function for a layered paint: <see cref="DamageAt(IEnumerable{ValueTuple{int, int}}, MapIntent)"/>
    /// for the ground, and for a cell of one of <paramref name="thingLayers"/> standing on an island more than one
    /// team's spawns stand on, or one no team owns, the team of the image that drew it. That image is read from
    /// <paramref name="images"/>, else it is the image of the spawn nearest the cell; the team is the one whose
    /// spawn that image places. So a thing mirrored across shared ground wears each side's colour, and an island a
    /// single team owns tints whatever stands on it in that team's.</summary>
    public static Func<string, int, int, int> DamageAt(IEnumerable<(int X, int Z)> footprint, MapIntent intent,
        IReadOnlySet<string> thingLayers, IReadOnlyDictionary<(string Layer, int X, int Z), int>? images)
    {
        var (cellToId, islandTeams, spawnTeams) = Ownership(footprint, intent);
        var damageByTeam = (intent.Teams ?? []).ToDictionary(t => t.Id, t => WoolColors.DamageOf(t.Color));
        var teamOfImage = new Dictionary<int, string>();
        foreach (var spawn in intent.Spawns.Where(spawn => damageByTeam.ContainsKey(spawn.Team)))
            teamOfImage.TryAdd(spawn.Stamp.Image, spawn.Team);
        var spawns = intent.Spawns.Where(spawn => damageByTeam.ContainsKey(spawn.Team)).ToList();

        int Damage(string? team) => team is not null && damageByTeam.TryGetValue(team, out var dmg) ? dmg : -1;
        int NearestImage(int x, int z) => spawns
            .MinBy(spawn => Math.Pow(spawn.Point.X - (x + 0.5), 2) + Math.Pow(spawn.Point.Z - (z + 0.5), 2))!.Stamp.Image;

        return (layer, x, z) =>
        {
            if (!cellToId.TryGetValue((x, z), out var id)) return -1;
            var owner = islandTeams.GetValueOrDefault(id.ToString(), Neutral);
            var single = owner != Neutral && spawnTeams.GetValueOrDefault(id) is not { Count: > 1 };
            if (single || !thingLayers.Contains(layer) || spawns.Count == 0) return Damage(owner);
            var image = images is not null && images.TryGetValue((layer, x, z), out var drawn) ? drawn : NearestImage(x, z);
            return Damage(teamOfImage.GetValueOrDefault(image));
        };
    }

    /// <summary>The islands more than one team's spawns stand on. A tint is one colour per island, so such an
    /// island is ground the paint cannot tell apart — every cell of it wears one team's colour whoever walks
    /// there (<c>PT5</c>), and a board whose land is one island is the whole map.</summary>
    public static IReadOnlyList<SharedIsland> Shared(IEnumerable<(int X, int Z)> footprint, MapIntent intent)
    {
        var (cellToId, islandTeams, spawnTeams) = Ownership(footprint, intent);
        var shared = spawnTeams.Where(entry => entry.Value.Count > 1).Select(entry => entry.Key).ToHashSet();
        if (shared.Count == 0) return [];

        var cells = new Dictionary<int, List<(int X, int Z)>>();
        foreach (var (cell, id) in cellToId)
        {
            if (!shared.Contains(id)) continue;
            if (!cells.TryGetValue(id, out var held)) cells[id] = held = [];
            held.Add(cell);
        }

        return
        [
            .. shared.Order().Select(id => new SharedIsland(
                id.ToString(), islandTeams.GetValueOrDefault(id.ToString(), Neutral),
                spawnTeams[id], cells.GetValueOrDefault(id, []))),
        ];
    }

    // Decompose once and resolve each island's owner: stored IslandTeams first, then anchors, else neutral.
    // SpawnTeams is the same walk read for who enters an island rather than for who owns it.
    private static (IReadOnlyDictionary<(int X, int Z), int> CellToId,
                    Dictionary<string, string> IslandTeams,
                    Dictionary<int, List<string>> SpawnTeams) Ownership(
        IEnumerable<(int X, int Z)> footprint, MapIntent intent)
    {
        var islands = Columns.Of(footprint.Select(cell => (Column)cell)).Components(Neighbours.Eight)
            .OrderByDescending(island => island.Count).ThenBy(island => island.Min(cell => (cell.X, cell.Z))).ToList();
        var cellToId = new Dictionary<(int X, int Z), int>();
        for (var index = 0; index < islands.Count; index++)
            foreach (var cell in islands[index]) cellToId[cell] = index + 1;
        var stored = intent.IslandTeams ?? new();
        var teamIds = (intent.Teams ?? []).Select(t => t.Id).ToHashSet();

        int? IslandAt(double x, double z)
            => cellToId.TryGetValue(((int)Math.Floor(x), (int)Math.Floor(z)), out var id) ? id : null;

        // anchor team per island — a spawn wins over a wool.
        var anchor = new Dictionary<int, string>();
        var spawnTeams = new Dictionary<int, List<string>>();
        foreach (var spawn in intent.Spawns)
        {
            if (IslandAt(spawn.Point.X, spawn.Point.Z) is not { } id) continue;
            anchor.TryAdd(id, spawn.Team);
            if (!teamIds.Contains(spawn.Team)) continue;
            if (!spawnTeams.TryGetValue(id, out var teams)) spawnTeams[id] = teams = [];
            if (!teams.Contains(spawn.Team)) teams.Add(spawn.Team);
        }
        foreach (var wool in intent.Wools ?? [])
            if (IslandAt(wool.Spawn.X, wool.Spawn.Z) is { } id) anchor.TryAdd(id, wool.Owner);

        var islandTeams = new Dictionary<string, string>(islands.Count);
        for (var id = 1; id <= islands.Count; id++)
        {
            var key = id.ToString();
            var team = stored.TryGetValue(key, out var v) && !string.IsNullOrEmpty(v) ? v
                     : anchor.GetValueOrDefault(id, Neutral);
            islandTeams[key] = teamIds.Contains(team) ? team : Neutral;   // unknown/blank/sentinel → neutral
        }
        return (cellToId, islandTeams, spawnTeams);
    }
}

/// <summary>An island more than one team's spawns stand on: which island, the one team
/// <see cref="TeamTerritory.Assign"/> gave it, the teams that enter it in spawn order, and its cells — what a
/// caller asking whether the paint there says whose land it is has to walk.</summary>
public sealed record SharedIsland(
    string Island, string Owner, IReadOnlyList<string> Teams, IReadOnlyList<(int X, int Z)> Cells);
