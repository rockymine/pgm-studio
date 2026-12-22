using PgmStudio.Vocabulary;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Intent;
using PgmStudio.World;

namespace PgmStudio.Criteria;

/// <summary>The criterion that the land on an attacker's way to a wool narrows to no neck far thinner than the land beyond it.</summary>
public static class NeckCriteria
{
    /// <summary>No neck on the way to a wool, off the build zone, is a sixth of the land beyond.</summary>
    public static readonly Criterion WoolNeckContrast = Criterion.Complaint("woolNeckContrast",
        "No neck on the way to a wool, off the build zone, is a sixth of the land beyond.", PieceKinds.WoolSpawn, "extent breadth", Limit.Least(nameof(Dip), Dip, "share"), Limit.Most(nameof(Beyond), Beyond, "stations"), Limit.Most(nameof(Contrast), Contrast, "times"), Limit.Most(nameof(Reach), Reach, "blocks"));

    /// <summary>Every neck criterion, each a complaint.</summary>
    public static readonly IReadOnlyList<Criterion> All = [WoolNeckContrast];

    /// <summary>A neck is land no wider than this share of the widest land between it and the room.</summary>
    public const double Dip = 0.6;

    /// <summary>How many stations past a neck the land beyond it is read over.</summary>
    public const int Beyond = 30;

    /// <summary>The land beyond a neck at fault is at least this many times as wide as the neck.</summary>
    public const int Contrast = 6;

    /// <summary>How far round a station a square of land holding it is looked for.</summary>
    public const int Reach = 40;

    /// <summary>A neck on the way from the room back toward a spawn, with how wide it and the land round it are.</summary>
    /// <param name="At">The station of its narrowest land.</param>
    /// <param name="Width">The narrowest land's breadth.</param>
    /// <param name="Wider">The widest land within <see cref="Beyond"/> stations past it.</param>
    /// <param name="First">The first station of land no wider than half again the neck.</param>
    /// <param name="Last">The last such station.</param>
    public sealed record Neck(int At, int Width, int Wider, int First, int Last);

    /// <summary>Every wool at fault, with the narrow stretch of its attackers' way.</summary>
    public static IReadOnlyList<Judgement> Judge(VoxelWorld world, WorldProvenance record, Standing standing,
        IReadOnlySet<(int X, int Z)> zone, WalkGround ground)
    {
        var expanded = SymmetryExpander.Expand(standing.Intent);
        var land = Extent.Land(world, record, zone, Math.Max(0, standing.Intent.KillHeight ?? 0));
        var faults = new List<Judgement>();
        foreach (var wool in expanded.Wools ?? [])
        {
            if (OnFoot.Seat(standing.PointOf(wool), ground) is not { } goal) continue;
            var room = record.BlocksOf(wool.Stamp).Keys.ToHashSet();
            var way = expanded.Spawns.Where(spawn => !string.Equals(spawn.Team, wool.Owner, StringComparison.OrdinalIgnoreCase))
                .Select(spawn => OnFoot.Seat(standing.PointOf(spawn), ground) is { } seat ? Walk.Between(seat, goal, ground) : null)
                .OfType<WalkPath>().MinBy(path => path.Cost.Distance);
            if (way is null) continue;
            var stations = way.Places.Reverse().SkipWhile(place => room.Contains((place.X, place.Z)))
                .DistinctBy(place => (place.X, place.Z)).ToList();
            var breadth = Extent.Breadth(land, [.. stations.Select(place => (place.X, place.Z))], Reach);
            if (Find(breadth) is not { } neck || neck.Wider < Contrast * neck.Width) continue;
            var at = stations[neck.At];
            if (zone.Any(cell => Math.Max(Math.Abs(cell.X - at.X), Math.Abs(cell.Z - at.Z)) <= 1)) continue;
            faults.Add(WoolNeckContrast.Fails(wool.Stamp.ToString(),
                [.. stations.Skip(neck.First).Take(neck.Last - neck.First + 1).Select(place => (place.X, place.Y - 1, place.Z))]));
        }
        return faults;
    }

    /// <summary>The first neck along <paramref name="breadth"/>, read from the room outward, or null.</summary>
    public static Neck? Find(IReadOnlyList<int> breadth)
    {
        for (var station = 3; station < breadth.Count; station++)
        {
            var roomSide = breadth.Take(station).Max();
            if (breadth[station] > Dip * roomSide) continue;
            var narrowest = station;
            while (narrowest + 1 < breadth.Count && breadth[narrowest + 1] <= breadth[narrowest]) narrowest++;
            var wider = breadth.Skip(narrowest).Take(Beyond).Max();
            if (breadth[narrowest] > Dip * wider) continue;
            var (first, last) = (narrowest, narrowest);
            while (last + 1 < breadth.Count && breadth[last + 1] <= 1.5 * breadth[narrowest]) last++;
            while (first - 1 >= 0 && breadth[first - 1] <= 1.5 * breadth[narrowest]) first--;
            return new Neck(narrowest, breadth[narrowest], wider, first, last);
        }
        return null;
    }
}
