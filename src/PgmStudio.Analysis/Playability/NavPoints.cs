using PgmStudio.Minecraft.Movement;
namespace PgmStudio.Analysis.Playability;

using PgmStudio.Vocabulary;
using PgmStudio.Geom;

using Dict = Dictionary<string, object?>;

/// <summary>One place a match starts or ends a journey at, as the map document states it: a spawn, a wool, a
/// destroyable, a core, a control point, a flag post or a score box. <see cref="Owner"/> is the team that defends it, which is what tells the journey a
/// team must make to a goal from the one it makes to its own — an attacker has to stand on the goal, and a
/// defender only has to reach the border of the ground its own goal's protection bars it from.</summary>
/// <param name="Kind">What it is: <c>spawn</c>, <c>wool</c>, <c>destroyable</c>, <c>core</c>, <c>point</c>,
/// <c>flag</c> or <c>scorebox</c>.</param>
/// <param name="Name">What names it — a team for a spawn, a colour for a wool, the goal's own name.</param>
/// <param name="Owner">The team that defends it — a spawn's own team, a destroyable's or core's stated owner,
/// and for a wool the team its room belongs to — <c>wool.team</c>, which the document carries because the
/// codec infers it from the teams the monuments do not name. Empty where the document names none.</param>
/// <param name="X">Where it stands, east–west.</param>
/// <param name="Z">Where it stands, north–south.</param>
/// <param name="Y">Which storey of that cell it is on, where the document states one — the floor of a spawn's
/// box, a wool's own location, a goal region's underside. Null where the region carries no height, and then
/// the cell's lowest place is what is meant.</param>
public sealed record NavPoint(string Kind, string Name, string Owner, int X, int Z, int? Y = null)
{
    public Column Cell => (X, Z);

    /// <summary>Which place of <paramref name="ground"/> this point stands on: the storey nearest its stated
    /// height, or the cell's lowest where it states none. Null where the cell holds no place at all.</summary>
    public WalkPlace? Seat(WalkGround ground)
        => Y is { } height ? ground.Nearest(Cell, height) : ground.Stand(Cell);
}

/// <summary>
/// The places a match is played between, read off the map document once.
///
/// <para>Every playability derivation asks the same question of the document first — where are the spawns and
/// the goals — and each answer it gives has to agree, because the reads are compared against each other: the
/// export gate refuses on one, and a kit budget is judged against another. Two readers is two demand sets,
/// and the difference shows up as one read calling a board fine that the other refuses.</para>
///
/// <para>A goal states its position two ways and both are read: a <c>location</c> outright, or the centre of
/// the region it names. A region's centre is the covered column nearest its middle, so a horseshoe answers
/// with ground rather than with the gap it wraps around.</para>
/// </summary>
public static class NavPoints
{
    /// <summary>Every spawn, wool, destroyable, core, control point, flag post and score box a match is played
    /// between, in that order.</summary>
    /// <param name="data">The map document.</param>
    /// <param name="regions">The regions of the document.</param>
    /// <param name="over">The columns a region without an end is read in.</param>
    /// <param name="declared">Goals stated somewhere the document cannot carry them. A destroyable's region is
    /// the box the stamper built its blocks from, so a goal whose box is not cast yet is left out of the
    /// document rather than given a guessed one — correct for the contract, and it would leave every read
    /// before a build blind to that goal. A caller holding the authored intent passes its goals here; one the
    /// document already carries wins, since that one has been placed.</param>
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

    /// <summary>Every place a flag post stands a flag at: its point, each region it names, and the places of every
    /// post a composite holds.</summary>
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
