using PgmStudio.Minecraft.Movement;
namespace PgmStudio.Analysis.Playability;

using PgmStudio.Vocabulary;
using PgmStudio.Geom;

using Dict = Dictionary<string, object?>;

/// <summary>One place a journey starts or ends: a spawn, wool, destroyable, core, point, flag or score box.</summary>
/// <param name="Kind">One of `spawn|wool|destroyable|core|point|flag|scorebox`.</param>
/// <param name="Name">A spawn's team, a wool's colour, else the goal's name.</param>
/// <param name="Owner">The defending team (a wool's <c>wool.team</c>), or empty.</param>
/// <param name="X">Its x block.</param>
/// <param name="Z">Its z block.</param>
/// <param name="Y">The storey it is on; null takes the cell's lowest place.</param>
public sealed record NavPoint(string Kind, string Name, string Owner, int X, int Z, int? Y = null)
{
    public Column Cell => (X, Z);

    /// <summary>Which place of <paramref name="ground"/> this point stands on: the storey nearest its stated
    /// height, or the cell's lowest where it states none. Null where the cell holds no place at all.</summary>
    public WalkPlace? Seat(WalkGround ground)
        => Y is { } height ? ground.Nearest(Cell, height) : ground.Stand(Cell);
}

/// <summary>The places a match is played between: the one answer every playability check reads off the map document.</summary>
public static class NavPoints
{
    /// <summary>Every spawn, wool, destroyable, core, control point, flag post and score box, in that order.</summary>
    /// <param name="data">The map document.</param>
    /// <param name="regions">What each region the document names covers.</param>
    /// <param name="over">The columns a region without an end is read in.</param>
    /// <param name="declared">Goals the document cannot carry yet; one the document states wins.</param>
    public static List<NavPoint> Of(Dict data, IRegionReader regions, ColumnRect over,
        IReadOnlyList<NavPoint>? declared = null)
    {
        var points = new List<NavPoint>();
        void Stand(string kind, string name, string owner, object? region)
        {
            if (regions.Middle(region, over) is { } at)
                points.Add(new NavPoint(kind, name, owner, at.X, at.Z, regions.LowestCourse(region)));
        }

        foreach (var spawn in MapDoc.AsList(data.GetValueOrDefault("spawns")).OfType<Dict>())
        {
            var team = spawn.GetValueOrDefault("team") as string ?? "";
            foreach (var region in MapDoc.SpawnRegions(spawn)) Stand("spawn", team, team, region);
        }

        foreach (var wool in MapDoc.AsList(data.GetValueOrDefault("wools")).OfType<Dict>())
        {
            var color = wool.GetValueOrDefault("color") as string ?? "";
            var owner = wool.GetValueOrDefault("team") as string ?? "";
            if (Stated(wool.GetValueOrDefault("location")) is { } at)
                points.Add(new NavPoint("wool", color, owner, at.x, at.z, at.y));
            else Stand("wool", color, owner, wool.GetValueOrDefault("wool_room_region"));
        }

        foreach (var destroyable in MapDoc.AsList(data.GetValueOrDefault("destroyables")).OfType<Dict>())
        {
            // `show: false` marks a destroyable that is decoration rather than an objective — the same
            // reading `Destroyable.IsObjective` takes.
            if (destroyable.GetValueOrDefault("show") is false) continue;
            var owner = destroyable.GetValueOrDefault("owner") as string ?? "";
            var name = destroyable.GetValueOrDefault("name") as string ?? owner;
            Stand("destroyable", name, owner, destroyable.GetValueOrDefault("region"));
        }

        foreach (var core in MapDoc.AsList(data.GetValueOrDefault("cores")).OfType<Dict>())
        {
            var owner = core.GetValueOrDefault("owner") as string ?? "";
            Stand("core", owner, owner, core.GetValueOrDefault("region"));
        }

        // A control point is a goal nobody owns: it belongs to whoever is standing on it, so it carries no
        // owner and every team is simply required to reach it. Seated on its capture region, which is the
        // ground a player holds it from — the pad under it and the air a body occupies.
        var hills = MapDoc.AsList(data.GetValueOrDefault("control_points")).OfType<Dict>().ToList();
        foreach (var (hill, name) in hills.Zip(
                     ControlPointNaming.Displayed(hills.Select(h => h.GetValueOrDefault("name") as string))))
        {
            var capture = hill.GetValueOrDefault("capture_region");
            Stand("point", name, "", regions.Middle(capture, over) is null ? hill.GetValueOrDefault("progress_region") : capture);
        }

        // A flag post is where a flag stands and comes back to, so each of its places is a goal: a flag's
        // attackers walk to it, and every team walks to an unowned flag's. Owned as its flag is, seated on its
        // point or on the region each place is.
        var namedPosts = MapDoc.AsList(data.GetValueOrDefault("flag_posts")).OfType<Dict>()
            .Where(post => post.GetValueOrDefault("id") is string { Length: > 0 })
            .GroupBy(post => (string)post["id"]!)
            .ToDictionary(group => group.Key, group => group.First());
        foreach (var flag in MapDoc.AsList(data.GetValueOrDefault("flags")).OfType<Dict>())
        {
            var owner = flag.GetValueOrDefault("owner") as string ?? "";
            var name = flag.GetValueOrDefault("name") as string is { Length: > 0 } stated
                ? stated : flag.GetValueOrDefault("id") as string ?? "";
            var post = flag.GetValueOrDefault("post") as Dict
                       ?? namedPosts.GetValueOrDefault(flag.GetValueOrDefault("post_id") as string ?? "");
            foreach (var (x, z, y) in Places(post, regions, over))
                points.Add(new NavPoint("flag", name, owner, x, z, y));
        }

        // A score box pays the team that walks into it, so it is a goal a player has to stand in; seated on its
        // region and owned by nobody, since what is asked is that a player can get there at all.
        if (data.GetValueOrDefault("score") is Dict score)
            foreach (var box in MapDoc.AsList(score.GetValueOrDefault("boxes")).OfType<Dict>())
            {
                var team = box.GetValueOrDefault("filter") as string ?? "";
                Stand("scorebox", team.Length > 0 ? $"{team} score box" : "score box", "", box.GetValueOrDefault("region"));
            }

        if (declared is { Count: > 0 })
        {
            var carried = points.Select(point => (point.Kind, point.Name, point.Owner)).ToHashSet();
            points.AddRange(declared.Where(goal => !carried.Contains((goal.Kind, goal.Name, goal.Owner))));
        }
        return points;
    }

    private static IEnumerable<(int x, int z, int? y)> Places(Dict? post, IRegionReader regions, ColumnRect over)
    {
        if (post is null) yield break;
        if (Stated(post.GetValueOrDefault("point")) is { } at) yield return at;
        foreach (var id in MapDoc.AsList(post.GetValueOrDefault("regions")))
        {
            if (regions.Middle(id, over) is { } inside) yield return (inside.X, inside.Z, regions.LowestCourse(id));
        }
        foreach (var child in MapDoc.AsList(post.GetValueOrDefault("posts")).OfType<Dict>())
            foreach (var place in Places(child, regions, over)) yield return place;
    }

    private static (int x, int z, int? y)? Stated(object? location)
    {
        var at = MapDoc.AsDict(location);
        if (MapDoc.Num(at.GetValueOrDefault("x")) is not { } x || MapDoc.Num(at.GetValueOrDefault("z")) is not { } z) return null;
        var held = Column.Holding(x, z);
        return (held.X, held.Z, MapDoc.Num(at.GetValueOrDefault("y")) is { } y ? Column.AxisHolding(y) : null);
    }
}
