using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.Intent;

namespace PgmStudio.Build.Reading;

/// <summary>The islands of a footprint, numbered as the map's stored islands are, and the team that owns each.</summary>
public static class TeamTerritory
{
    /// <summary>The sentinel for land owned by no team. Neutral is the same as unassigned — the better word.</summary>
    public const string Neutral = "neutral";

    /// <summary>Per island number, the owning team or <see cref="Neutral"/>: a stored owner, else a spawn's team, else a wool's owner.</summary>
    public static Dictionary<string, string> Assign(IEnumerable<Column> footprint, MapIntent intent)
        => Ownership(footprint, intent).IslandTeams;

    /// <summary>The team colour of each cell as a damage value from 0 to 15, or -1 for neutral ground.</summary>
    public static Func<int, int, int> DamageAt(IEnumerable<Column> footprint, MapIntent intent)
    {
        var at = DamageAt(footprint, intent, new HashSet<string>(), null);
        return (x, z) => at("", x, z);
    }

    /// <summary>The team colour of each layer's cell, read on shared ground from <paramref name="images"/> or the
    /// nearest spawn.</summary>
    public static Func<string, int, int, int> DamageAt(IEnumerable<Column> footprint, MapIntent intent,
        IReadOnlySet<string> pieceLayers, IReadOnlyDictionary<(string Layer, int X, int Z), int>? images)
    {
        var (cellToId, islandTeams, spawnTeams) = Ownership(footprint, intent);
        var damageByTeam = (intent.Teams ?? []).ToDictionary(t => t.Id, t => WoolColors.DamageOf(t.Color));
        var teamOfImage = new Dictionary<int, string>();
        var spawns = intent.Spawns.Where(spawn => damageByTeam.ContainsKey(spawn.Team)).ToList();
        foreach (var spawn in spawns) teamOfImage.TryAdd(spawn.Stamp.Image, spawn.Team);

        int Damage(string? team) => team is not null && damageByTeam.TryGetValue(team, out var dmg) ? dmg : -1;

        string? NearestTeam(Column cell)
        {
            var distances = spawns.Select(spawn => (spawn.Team, Distance: (cell.At(spawn.Point.Y) - spawn.Point).Length)).ToList();
            var least = distances.Min(entry => entry.Distance);
            var nearest = distances.Where(entry => entry.Distance < least + 1e-6).Select(entry => entry.Team).Distinct().ToList();
            return nearest.Count == 1 ? nearest[0] : null;
        }

        return (layer, x, z) =>
        {
            if (!cellToId.TryGetValue((x, z), out var id)) return -1;
            var owner = islandTeams.GetValueOrDefault(id.ToString(), Neutral);
            var several = spawnTeams.GetValueOrDefault(id) is { Count: > 1 };
            if (spawns.Count == 0 || !several && (owner != Neutral || !pieceLayers.Contains(layer))) return Damage(owner);
            return Damage(images is not null && images.TryGetValue((layer, x, z), out var drawn)
                ? teamOfImage.GetValueOrDefault(drawn)
                : NearestTeam((x, z)));
        };
    }

    /// <summary>The spawn whose point lies nearest a column in plan, the first on a tie, or null where none is.</summary>
    internal static SpawnIntent? NearestSpawn(IEnumerable<SpawnIntent> spawns, Column cell) =>
        spawns.MinBy(spawn => (cell.At(spawn.Point.Y) - spawn.Point).Length);

    /// <summary>The columns of every island the spawns of more than one team stand on.</summary>
    public static Columns Shared(IEnumerable<Column> footprint, MapIntent intent)
    {
        var (cellToId, _, spawnTeams) = Ownership(footprint, intent);
        return Columns.Of(cellToId.Where(cell => spawnTeams.GetValueOrDefault(cell.Value) is { Count: > 1 }).Select(cell => (Column)cell.Key));
    }

    // Decompose once and resolve each island's owner: stored IslandTeams first, then anchors, else neutral.
    // SpawnTeams is the same walk read for who enters an island rather than for who owns it.
    private static (IReadOnlyDictionary<Column, int> CellToId,
                    Dictionary<string, string> IslandTeams,
                    Dictionary<int, List<string>> SpawnTeams) Ownership(
        IEnumerable<Column> footprint, MapIntent intent)
    {
        var islands = Columns.Of(footprint).Components(Neighbours.Eight)
            .OrderByDescending(island => island.Count).ThenBy(island => island.Min(cell => (cell.X, cell.Z))).ToList();
        var cellToId = new Dictionary<Column, int>();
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

