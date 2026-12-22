using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;

namespace PgmStudio.Analysis.Playability;

using PgmStudio.Analysis.Region;
using PgmStudio.Geom;
using PgmStudio.Analysis.Scan;
using PgmStudio.Geom.Algorithms;

using Dict = Dictionary<string, object?>;

/// <summary>
/// Objective-chain traversability: is the spawn↔wool chain connected over the ground a walk runs on? The
/// places are split into components by <see cref="Walk.Components"/> — the flood over the same edges a
/// distance is solved across — and every objective point is seated on the storey it names and read for the
/// component it lands in; the chain is traversable when they all share one.
///
/// <para>It is the <b>walk's</b> ground and not a second reading of the same board, which is what keeps this
/// verdict and a measured distance from disagreeing about whether there is a way. A column with two standable
/// surfaces is two places here as it is there, so a deck and the gallery under it are one component only
/// where something joins them.</para>
///
/// <para>A destroyable and a core gate <see cref="Result.Connected"/> exactly as a spawn and a wool do (the
/// author's ruling). The goal itself floats a few blocks above its terrain by design, so the point judged is
/// the nearest navigable ground around it rather than its own column — what the gate refuses is a goal whose
/// approach ground the spawns cannot reach, which is a match nobody can finish.</para>
///
/// <para><b>Protection regions are checked per team.</b> One navigability map cannot see the one way a small
/// floating goal genuinely becomes unreachable: an <c>enter</c> rule barring the attacking team from the
/// ground its approach crosses — a goal tucked behind an oversized spawn protection. So where the map's apply
/// rules deny a team entry somewhere, that team gets its own navigable set with the denied cells removed, and
/// every goal that team must contest (the other teams' wools, destroyables and cores) has to share a component
/// with that team's own spawn over it. A filter that cannot be resolved to a team denies nobody, so an exotic
/// wiring can only ever under-refuse, never invent a blockage.</para>
///
/// <para><b>A team's own goal is asked for the border rather than the goal.</b> A wool room bars its defender
/// by design — that rule is what makes defending it mean anything — so standing on the wool is a journey the
/// defender never makes and cannot be what the verdict asks of it. What it must still be able to do is walk
/// up to the room: the ground it may stand on has to reach the barred patch the goal stands in, which is the
/// protection's own border. The patch is the goal's 4-connected area of that team's denied cells, so a second
/// protection on the way is a wall and not a way round, and a team cut off from its own wool room by terrain
/// is refused exactly as an attacker cut off from the wool is.</para>
/// </summary>
public static class Traversability
{
    /// <summary>A navigation point and the component it landed in — the annotation this verdict computes
    /// over a point the document states, rather than anything the point itself carries.</summary>
    public sealed record Landing(NavPoint Point, int Component);
    /// <summary>A gating point the verdict could not connect. <see cref="For"/> names the team whose own
    /// navigable set cut it off, where the cause is a per-team entry denial — null where the whole map's
    /// navigability already fails to reach it, whoever walks.</summary>
    public sealed record IsolatedPoint(string Kind, string Name, string? For = null);
    /// <summary>The verdict: whether everything is connected, into how many grounds the points fell, the
    /// finding when they are not (<c>EX1</c>, naming the places cut off), and the points it read.</summary>
    public sealed record Result(bool Connected, int ComponentCount, Findings Findings,
        bool HaveLayers, List<Landing> Points, List<IsolatedPoint> Isolated)
    {
        /// <summary>The verdict in a sentence: the finding's, or that everything is connected.</summary>
        public string Message => Findings.FirstOrDefault()?.Message ?? "every spawn and objective stands on one walkable ground";
    }

    /// <summary>The verdict over <paramref name="ground"/> — <see cref="WorldWalk.Ground"/> on a scanned map,
    /// the built world's on a board the studio builds. <b>declared</b> is goals the document cannot carry — see
    /// <see cref="NavPoints.Of"/>. Absent, the verdict is over what the document states, which on a map whose
    /// goals are not placed yet is its spawns and nothing else. <b>woolSources</b> is where the scanned world
    /// holds each colour of wool; a wool whose stated location lies outside the ground is judged where its
    /// source is instead (<see cref="WoolSeat"/>).</summary>
    public static Result Check(Dict data, WalkGround ground, IReadOnlyList<NavPoint>? declared = null,
        IReadOnlyList<WoolSources.Source>? woolSources = null)
    {
        var box = ground.Bounds;
        var haveLayers = ground.Ground.Count > 0;

        var components = Walk.Components(ground);
        var owned = NavPoints.Of(data, (box.MinX, box.MinZ, box.MaxX, box.MaxZ), declared);
        if (haveLayers && woolSources is { Count: > 0 })
        {
            var extent = ColumnRect.Around(ground.Ground.Select(place => place.Cell).ToHashSet());
            owned = [.. owned.Select(point => WoolSeat(point, extent, woolSources))];
        }
        var placed = owned.Select(point => new Landing(point, ComponentOf(point, ground, components))).ToList();

        // Every goal gates the export refusal — destroyables, cores and control points included (the author's
        // ruling). A destroyable or a core floats a few blocks above the terrain by design, so what is judged
        // is not its own column but the ground around it — the seat below reads the nearest place a player
        // stands on — and a goal whose approach ground is cut off from the spawns is a match nobody can
        // finish, exactly as an unreachable wool is. A control point, a flag post and a score box are goals a player
        // has to stand **on**, which is the same question asked of the pad, the banner or the box itself.
        var gating = placed.Where(p => p.Point.Kind is "spawn" or "wool" or "destroyable" or "core" or "point" or "flag" or "scorebox").ToList();
        var comps = gating.Where(p => p.Component > 0).Select(p => p.Component).ToList();
        var distinct = comps.ToHashSet();
        // most-common component; ties broken by first appearance in `comps` (matches Counter.most_common)
        var main = 0;
        if (comps.Count > 0)
        {
            var counts = comps.GroupBy(c => c).ToDictionary(g => g.Key, g => g.Count());
            var maxCount = counts.Values.Max();
            main = comps.First(c => counts[c] == maxCount);
        }
        // A point off the ground entirely (Component == 0) is isolated whatever `main` came out to —
        // including the degenerate case where every gating point is off it, so `main` itself stays 0 and a
        // check against `!= main` alone would call zero points isolated despite none of them being reachable.
        var isolated = gating.Where(p => p.Component == 0 || p.Component != main)
            .Select(p => new IsolatedPoint(p.Point.Kind, p.Point.Name)).ToList();
        var elsewhere = isolated.Where(point => ScoresElsewhere(point, isolated, gating, data)).ToList();
        isolated.RemoveAll(elsewhere.Contains);
        var connected = isolated.Count == 0;

        // The per-team half: where an enter rule bars a team somewhere, that team walks its own map. Only run
        // when the whole-map chain holds — a globally isolated point is already named above, and naming it
        // again per team would report one cause twice.
        if (connected)
        {
            var barred = TeamIsolations(data, owned, ground).ToList();
            var spared = barred.Where(point => ScoresElsewhere(point, barred, gating, data)).ToList();
            elsewhere.AddRange(spared);
            isolated.AddRange(barred.Except(spared));
            connected = isolated.Count == 0;
        }

        var message = isolated.Any(p => p.For is not null)
                ? $"{Wording.Count(isolated.Count, "objective")} cannot be walked to by a team over the ground its enter "
                  + "rule leaves it"
                : comps.Count == 0
                    ? "no spawn or objective stands on walkable ground"
                    : $"{Wording.Count(isolated.Count, "spawn or objective", "spawns or objectives")} cannot be walked to "
                      + $"from the rest: {string.Join(", ", isolated.Select(point => $"{point.Kind} {point.Name}"))}";
        var findings = connected ? Findings.None : Findings.Of(new Finding(ExportRules.NotTraversable, message,
            Subjects: [.. isolated.Select(point => point.For is { } team
                ? $"{point.Kind} {point.Name} (for {team})" : $"{point.Kind} {point.Name}")]));
        findings = new Findings([.. findings, .. elsewhere.DistinctBy(point => point.Name).Select(point => new Finding(ObjectiveRules.ScoreBoxOutOfReach,
            $"no route leads to the {point.Name}{(point.For is { } team ? $" as {team}" : "")}, and its team can score elsewhere",
            Severity.Complaint, Subjects: [point.Name]))]);
        return new Result(connected, distinct.Count, findings, haveLayers, placed, isolated);
    }

    private static bool ScoresElsewhere(IsolatedPoint cut, IReadOnlyList<IsolatedPoint> isolated, IReadOnlyList<Landing> gating, Dict data)
    {
        if (cut.Kind != "scorebox") return false;
        if (data.GetValueOrDefault("score") is Dict score && score.GetValueOrDefault("kills") is { } paid && Convert.ToDouble(paid) > 0) return true;
        return gating.Select(landing => landing.Point)
            .Where(point => point.Kind != "spawn" && (point.Kind != "scorebox" || point.Name == cut.Name))
            .GroupBy(point => (point.Kind, point.Name))
            .Any(points => points.Count() > isolated.Count(lost => (lost.Kind, lost.Name) == points.Key && lost.For == cut.For));
    }

    /// <summary>The component a point lands in, or 0 where nothing near it is standable. A marker's own cell
    /// can be off the ground — a wool a block into a wall, a goal floating over its terrain — so the cell is
    /// snapped within <see cref="SnapRadius"/> first and the point is then seated on the storey it names.
    /// </summary>
    private static int ComponentOf(NavPoint point, WalkGround ground,
        IReadOnlyDictionary<WalkPlace, int> components)
        => ((Column)point.Cell).NearestWithin(SnapRadius, near => ground.Footprint.Contains(near)) is { } cell
            && (point with { X = cell.X, Z = cell.Z }).Seat(ground) is { } place
            ? components.GetValueOrDefault(place)
            : 0;

    private static NavPoint WoolSeat(NavPoint point, ColumnRect extent, IReadOnlyList<WoolSources.Source> sources)
    {
        if (point.Kind != "wool") return point;
        if (point.X >= extent.MinX && point.X < extent.MaxX && point.Z >= extent.MinZ && point.Z < extent.MaxZ) return point;

        var colour = WoolColors.Nearest(point.Name);
        var ofColour = sources.Where(source => source.Color == colour).ToList();
        if (ofColour.Where(source => source.Type == "pgm_spawner").MaxBy(source => source.Count) is { } module)
            return point with { X = module.X, Z = module.Z, Y = null };
        if (ofColour.Where(source => source.Type is "spawner" or "chest").MaxBy(source => source.Count) is { } handed)
            return point with { X = handed.X, Z = handed.Z, Y = handed.Y };
        return point;
    }

    /// <summary>The barred cell a goal stands in: its own, or the nearest within <see cref="SnapRadius"/>, since a
    /// wool is stated on its room's edge as often as inside it — a location of 128.5 against a room whose
    /// rectangle ends at 128 is a column the rule does not bar. Null where nothing near the goal is barred.</summary>
    private static (int X, int Z)? BarredNear((int X, int Z) cell, IReadOnlySet<(int X, int Z)> denied)
    {
        for (var radius = 0; radius <= SnapRadius; radius++)
        {
            (int X, int Z)? nearest = null; var best = int.MaxValue;
            for (var dx = -radius; dx <= radius; dx++)
                for (var dz = -radius; dz <= radius; dz++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dz)) != radius || !denied.Contains((cell.X + dx, cell.Z + dz))) continue;
                    var distance = dx * dx + dz * dz;
                    if (distance < best) (best, nearest) = (distance, (cell.X + dx, cell.Z + dz));
                }
            if (nearest is not null) return nearest;
        }
        return null;
    }

    /// <summary>How far a marker's cell may be off the ground and still be read as standing on it.</summary>
    private const int SnapRadius = 3;

    /// <summary>Every goal a team cannot get to over the ground an <c>enter</c> denial leaves it, across all
    /// teams. Each team an apply rule denies somewhere walks the navigable set minus its denied cells, from
    /// its own spawns to every goal — a goal it must contest has to be stood on, and its own has to be
    /// walked up to.</summary>
    private static IEnumerable<IsolatedPoint> TeamIsolations(Dict data, List<NavPoint> owned, WalkGround shared)
    {
        var over = shared.Bounds;
        if (over.Width <= 0 || over.Depth <= 0) yield break;

        var teams = owned.Where(point => point.Kind == "spawn" && point.Owner.Length > 0)
            .Select(point => point.Owner).Distinct().ToList();

        foreach (var team in teams)
        {
            // The team's own walk, narrowed the same way a measured distance for that team is — one rule for
            // what an enter denial takes away, whether the question is "is there a way" or "how far".
            if (EntryDenials.For(data, team, over) is not { } barred) continue;
            var denied = barred.Cells;

            var ground = WorldWalk.Without(shared, barred.Bars);
            var components = Walk.Components(ground);
            var spawns = owned.Where(point => point.Kind == "spawn" && point.Owner == team).ToList();
            var spawnComponents = spawns
                .Select(point => ComponentOf(point, ground, components))
                .Where(component => component > 0)
                .ToHashSet();

            foreach (var point in owned)
            {
                if (point.Kind == "spawn") continue;
                var component = ComponentOf(point, ground, components);
                if (component > 0 && spawnComponents.Contains(component)) continue;
                if (point.Owner == team && BarredNear(point.Cell, denied) is { } at
                    && Approaches(point, at, shared, barred, spawns, EntryDenials.Protection(data, team, at, over)))
                    continue;
                yield return new IsolatedPoint(point.Kind, point.Name, For: team);
            }
        }
    }

    /// <summary>Whether a team can walk up to a goal of its own it may not stand on: the same journey from its
    /// own spawns, over its own ground plus the one barred patch the goal stands in (<paramref name="at"/>). Reaching that patch is
    /// reaching the protection's border, which is as far as a defender of a wool room ever goes and is
    /// therefore the whole of what the goal asks of its own team. The patch is the goal's 4-connected area of
    /// this team's denied cells, together with the named protection it stands in
    /// (<see cref="EntryDenials.Protection"/>), and nothing else is given back, so a route that would have to
    /// cross a second protection is still cut. False where nothing bars the team at the goal at all — the goal is then simply
    /// out of reach, whoever walks.</summary>
    private static bool Approaches(NavPoint goal, (int X, int Z) at, WalkGround shared,
        EntryDenials.Barred barred, List<NavPoint> spawns, IReadOnlySet<(int X, int Z)> protection)
    {
        var denied = barred.Cells;
        var patch = Columns.Of(denied.Select(cell => (Column)cell)).Reached([at])
            .Union(Columns.Of(protection.Where(denied.Contains).Select(cell => (Column)cell)));
        if (patch.IsEmpty) return false;

        var upTo = WorldWalk.Without(shared, place => !patch.Contains(place.Cell) && barred.Bars(place));
        var components = Walk.Components(upTo);
        var border = ComponentOf(goal, upTo, components);
        return border > 0 && spawns.Any(spawn => ComponentOf(spawn, upTo, components) == border);
    }
}
