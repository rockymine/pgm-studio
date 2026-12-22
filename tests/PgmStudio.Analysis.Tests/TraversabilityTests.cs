using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.Analysis.Scan;
using PgmStudio.Analysis.Playability;

namespace PgmStudio.Analysis.Tests;

using Dict = Dictionary<string, object?>;

/// <summary>
/// Synthetic traversability nav-point tests; full-corpus verification of the verdict + nav-points
/// runs in tools/PgmStudio.RoundTrip --traversability over the feature maps.
/// </summary>
public sealed class TraversabilityTests
{
    /// <summary>The verdict over a scanned board's own walk ground.</summary>
    private static Traversability.Result Walked(Dict data, SegmentIndex? segments,
        ColumnRect? bbox = null, IReadOnlyList<WoolSources.Source>? woolSources = null)
        => Traversability.Check(data, ScannedGround.Of(data, segments, bbox), woolSources: woolSources);

    /// <summary>A board of flat ground, read the way a scan is: every cell a one-block slab at the world
    /// floor, so it is both somewhere to stand and ground that reaches y=0.</summary>
    private static SegmentIndex Flat(IEnumerable<(int, int)> cells)
        => new(cells.Select(cell => (cell.Item1, cell.Item2, 0, 0)));

    private static Dict Xz(double x, double z) => new() { ["x"] = x, ["z"] = z };

    private static Dict Rect(double minx, double minz, double maxx, double maxz) => new()
    {
        ["type"] = "rectangle",
        ["min"] = Xz(minx, minz),
        ["max"] = Xz(maxx, maxz),
        ["bounds_2d"] = new Dict { ["min"] = Xz(minx, minz), ["max"] = Xz(maxx, maxz) },
    };

    /// <summary>A flag post is a goal the walk has to reach: one standing on ground nobody can walk to is an
    /// isolated objective, as an unreachable wool is.</summary>
    [Test]
    public async Task A_flag_post_off_the_walked_ground_is_isolated()
    {
        var data = new Dict
        {
            ["regions"] = new Dict { ["home"] = Rect(0, 0, 4, 4) },
            ["spawns"] = new List<object?> { new Dict { ["team"] = "red", ["regions"] = new List<object?> { new Dict { ["region"] = "home" } } } },
            ["flags"] = new List<object?>
            {
                new Dict
                {
                    ["id"] = "hill", ["name"] = "Hill",
                    ["post"] = new Dict { ["point"] = new Dict { ["x"] = 60.5, ["y"] = 1.0, ["z"] = 2.5 } },
                },
            },
        };
        var surface = new HashSet<(int, int)>();
        for (var x = 0; x < 10; x++) for (var z = 0; z < 4; z++) surface.Add((x, z));
        for (var x = 58; x < 64; x++) for (var z = 0; z < 4; z++) surface.Add((x, z));

        var cut = Walked(data, Flat(surface), bbox: new(-2, -2, 70, 10));
        await Assert.That(cut.Connected).IsFalse();
        await Assert.That(cut.Isolated.Select(point => (point.Kind, point.Name))).Contains(("flag", "Hill"));

        for (var x = 10; x < 58; x++) surface.Add((x, 1));
        await Assert.That(Walked(data, Flat(surface), bbox: new(-2, -2, 70, 10)).Connected).IsTrue()
            .Because("a lane across joins the post to the spawn");
    }

    private static Dict BoxAt(double x) => new() { ["region"] = Rect(x, 0, x + 3, 3), ["filter"] = "red" };

    /// <summary>A team that cannot reach any place to score cannot win; one that has another place is only told.</summary>
    [Test]
    public async Task A_score_box_out_of_reach_refuses_only_where_its_team_cannot_score_elsewhere()
    {
        Traversability.Result With(Dict score) => Walked(new Dict
        {
            ["regions"] = new Dict { ["home"] = Rect(0, 0, 4, 4) },
            ["spawns"] = new List<object?> { new Dict { ["team"] = "red", ["regions"] = new List<object?> { new Dict { ["region"] = "home" } } } },
            ["score"] = score,
        }, Flat(Enumerable.Range(0, 40).Select(i => (i % 10, i / 10)).ToHashSet()), bbox: new(-2, -2, 70, 10));

        var only = With(new Dict { ["boxes"] = new List<object?> { BoxAt(60) } });
        await Assert.That(only.Findings.Select(finding => (finding.Rule, finding.Severity)))
            .IsEquivalentTo([(ExportRules.NotTraversable, (Severity?)Severity.Refusal)]);

        foreach (var score in new[]
                 {
                     new Dict { ["boxes"] = new List<object?> { BoxAt(60), BoxAt(6) } },
                     new Dict { ["boxes"] = new List<object?> { BoxAt(60) }, ["kills"] = 1L },
                 })
        {
            var other = With(score);
            await Assert.That(other.Connected).IsTrue();
            await Assert.That(other.Findings.Select(finding => (finding.Rule, finding.Severity)))
                .IsEquivalentTo([(ObjectiveRules.ScoreBoxOutOfReach, (Severity?)Severity.Complaint)]);
        }

        await Assert.That(With(new Dict { ["boxes"] = new List<object?> { BoxAt(6) } }).Findings).IsEmpty();
    }

    [Test]
    public async Task Spawn_navpoint_lands_inside_a_disjoint_union_not_the_bounds_gap()
    {
        // Two 4×4 rooms 100 blocks apart. The union's bounding-box midpoint is (52,2) — squarely
        // in the empty gap between them, so the AABB-midpoint nav-point would land in void. The
        // interior point must instead sit inside one of the real rooms.
        var regions = new Dict
        {
            ["roomA"] = Rect(0, 0, 4, 4),
            ["roomB"] = Rect(100, 0, 104, 4),
            ["room"] = new Dict
            {
                ["type"] = "union",
                ["children"] = new List<object?> { "roomA", "roomB" },
                ["bounds_2d"] = new Dict { ["min"] = Xz(0, 0), ["max"] = Xz(104, 4) },
            },
        };
        var data = new Dict
        {
            ["regions"] = regions,
            ["spawns"] = new List<object?> { new Dict { ["team"] = "red", ["regions"] = new List<object?> { new Dict { ["region"] = "room" } } } },
            ["wools"] = new List<object?>(),
        };

        // Navigable surface covers both rooms but NOT the gap between them.
        var surface = new HashSet<(int, int)>();
        for (var x = 0; x < 4; x++) for (var z = 0; z < 4; z++) surface.Add((x, z));
        for (var x = 100; x < 104; x++) for (var z = 0; z < 4; z++) surface.Add((x, z));

        var res = Walked(data, Flat(surface), bbox: new(-2, -2, 110, 10));

        await Assert.That(res.Points.Count).IsEqualTo(1);
        var p = res.Points[0];
        var inRoomA = p.Point.X is >= 0 and < 4 && p.Point.Z is >= 0 and < 4;
        var inRoomB = p.Point.X is >= 100 and < 104 && p.Point.Z is >= 0 and < 4;
        await Assert.That(inRoomA || inRoomB).IsTrue();   // inside a real room, not the (52,2) gap
        await Assert.That(p.Component).IsGreaterThan(0);    // landed on a navigable component
    }

    [Test]
    public async Task Objective_on_terrain_beyond_the_region_aabb_is_not_clipped_to_isolated()
    {
        // A wool sits 100 blocks out on terrain that reaches it, but the only region (the spawn) is near
        // the origin — so the region AABB + margin stops well short of the wool. With no explicit bbox the
        // grid must still be sized to the terrain, or the far wool falls outside it and reads as isolated
        // however well the surface connects it.
        var data = new Dict
        {
            ["regions"] = new Dict { ["spawn"] = Rect(0, 0, 4, 4) },
            ["spawns"] = new List<object?> { new Dict { ["team"] = "red", ["regions"] = new List<object?> { new Dict { ["region"] = "spawn" } } } },
            ["wools"] = new List<object?> { new Dict { ["color"] = "blue", ["location"] = Xz(100, 2) } },
        };

        // Continuous walkable surface from the spawn out to the wool.
        var surface = new HashSet<(int, int)>();
        for (var x = 0; x <= 100; x++) for (var z = 0; z < 4; z++) surface.Add((x, z));

        var res = Walked(data, Flat(surface));   // no bbox — the export/gate path

        await Assert.That(res.Connected).IsTrue();
        await Assert.That(res.Isolated.Count).IsEqualTo(0);
        var wool = res.Points.Single(p => p.Point.Kind == "wool");
        await Assert.That(wool.Component).IsGreaterThan(0);   // in-grid, on the connected component
    }

    [Test]
    public async Task Rectangle_navpoint_matches_the_centre()
    {
        // Convex case: interior point of a rectangle coincides with its midpoint (parity-preserving
        // for every simple spawn/wool footprint in the corpus).
        var regions = new Dict { ["spawn"] = Rect(10, 20, 20, 30) };
        var data = new Dict
        {
            ["regions"] = regions,
            ["spawns"] = new List<object?> { new Dict { ["team"] = "blue", ["regions"] = new List<object?> { new Dict { ["region"] = "spawn" } } } },
            ["wools"] = new List<object?>(),
        };
        var surface = new HashSet<(int, int)>();
        for (var x = 10; x < 20; x++) for (var z = 20; z < 30; z++) surface.Add((x, z));

        var res = Walked(data, Flat(surface), bbox: new(0, 10, 30, 40));

        await Assert.That(res.Points.Count).IsEqualTo(1);
        await Assert.That(res.Points[0].Point.X).IsEqualTo(15);
        await Assert.That(res.Points[0].Point.Z).IsEqualTo(25);
    }

    [Test]
    public async Task Every_gating_point_off_grid_is_named_isolated_rather_than_reported_as_zero()
    {
        // Both spawns sit outside the analysed bbox entirely, so every gating point comes back
        // Component == 0 and `comps` (Component > 0 points) is empty. Without the fix, `main` stays at
        // its default 0 and an isolated filter of `Component != main` matches neither point (0 != 0 is
        // false), so a fully-disconnected map reports "0 spawn/wool point(s) are not reachable" and
        // names none of them — the one case an author most needs a name is the one that check could
        // not give.
        var regions = new Dict
        {
            ["red"] = Rect(-500, -500, -496, -496),
            ["blue"] = Rect(500, 500, 504, 504),
        };
        var data = new Dict
        {
            ["regions"] = regions,
            ["spawns"] = new List<object?>
            {
                new Dict { ["team"] = "red", ["regions"] = new List<object?> { new Dict { ["region"] = "red" } } },
                new Dict { ["team"] = "blue", ["regions"] = new List<object?> { new Dict { ["region"] = "blue" } } },
            },
            ["wools"] = new List<object?>(),
        };

        var res = Walked(data, null, bbox: new(-10, -10, 10, 10));

        await Assert.That(res.Connected).IsFalse();
        await Assert.That(res.Isolated.Count).IsEqualTo(2);
        await Assert.That(res.Isolated.Select(i => i.Name)).Contains("red");
        await Assert.That(res.Isolated.Select(i => i.Name)).Contains("blue");
        await Assert.That(res.Message).Contains("no spawn or objective stands on walkable ground");
    }

    [Test]
    public async Task A_declared_build_zone_over_void_is_a_route_and_a_void_denied_lane_is_not()
    {
        // The author's ruling (2026-08-16): before the lane timer fills it, a water lane is a void a player
        // falls into, so a map whose only spawn→wool route crosses one must refuse — the lane's columns have
        // no Y=0 ground and its deny(void) rule means nothing can be bridged across them. A build zone over
        // the same gap is the opposite thing: it is *meant* to be crossed, block by placed block, so it reads
        // navigable and the chain connects.
        var regions = new Dict
        {
            ["spawn"] = Rect(0, 0, 4, 4),
            ["lane"] = Rect(10, -5, 21, 10),
        };
        Dict Data(string? laneRule) => new()
        {
            ["regions"] = regions,
            ["spawns"] = new List<object?> { new Dict { ["team"] = "red", ["regions"] = new List<object?> { new Dict { ["region"] = "spawn" } } } },
            ["wools"] = new List<object?> { new Dict { ["color"] = "blue", ["location"] = Xz(26, 2) } },
            ["apply_rules"] = laneRule is null
                ? new List<object?>()
                : new List<object?> { new Dict { ["region"] = "lane", ["block_place"] = laneRule } },
        };

        // Ground on both banks, nothing across the lane: the surface walk ends at x=9 and resumes at x=21.
        var surface = new HashSet<(int, int)>();
        for (var x = 0; x < 10; x++) for (var z = 0; z < 4; z++) surface.Add((x, z));
        for (var x = 21; x < 30; x++) for (var z = 0; z < 4; z++) surface.Add((x, z));

        var built = Walked(Data("always"), Flat(surface), bbox: new(-5, -5, 35, 10));
        await Assert.That(built.Connected).IsTrue().Because("a granted build zone is bridged across");

        var denied = Walked(Data("deny(void)"), Flat(surface), bbox: new(-5, -5, 35, 10));
        await Assert.That(denied.Connected).IsFalse();
        await Assert.That(denied.Isolated.Select(i => i.Kind)).Contains("wool");
    }

    [Test]
    public async Task A_gap_no_rule_mentions_is_void_and_not_a_crossing()
    {
        // A map grants building by naming a region; ground nobody named is not a grant, so a cell outside
        // every apply rule is not walkable — otherwise a board could pass "all objectives connected" across
        // a void it cannot cross. The two banks below are 11 blocks apart with
        // nothing over the gap and nothing said about it.
        var data = new Dict
        {
            ["regions"] = new Dict { ["spawn"] = Rect(0, 0, 4, 4) },
            ["spawns"] = new List<object?> { new Dict { ["team"] = "red", ["regions"] = new List<object?> { new Dict { ["region"] = "spawn" } } } },
            ["wools"] = new List<object?> { new Dict { ["color"] = "blue", ["location"] = Xz(26, 2) } },
            ["apply_rules"] = new List<object?>(),
        };
        var surface = new HashSet<(int, int)>();
        for (var x = 0; x < 10; x++) for (var z = 0; z < 4; z++) surface.Add((x, z));
        for (var x = 21; x < 30; x++) for (var z = 0; z < 4; z++) surface.Add((x, z));

        var res = Walked(data, Flat(surface), bbox: new(-5, -5, 35, 10));
        await Assert.That(res.Connected).IsFalse();
        await Assert.That(res.Isolated.Select(i => i.Kind)).Contains("wool");
    }

    [Test]
    public async Task A_goal_behind_an_oversized_spawn_protection_refuses_for_the_team_it_bars()
    {
        // The one way a small floating goal genuinely becomes unreachable (the author's ruling): the ground
        // its approach crosses carries an enter rule barring the attacking team. The whole-map navigability
        // cannot see it — the surface connects — so the per-team pass walks red's own map, with the cells
        // blue's protection denies red taken out, and finds the wool cut off.
        var regions = new Dict
        {
            ["red-spawn"] = Rect(0, 0, 4, 4),
            ["blue-prot"] = Rect(24, -5, 34, 15),
        };
        Dict Data(bool withProtection) => new()
        {
            ["regions"] = regions,
            ["filters"] = new Dict { ["only-blue"] = new Dict { ["type"] = "team", ["team"] = "blue" } },
            ["spawns"] = new List<object?> { new Dict { ["team"] = "red", ["regions"] = new List<object?> { new Dict { ["region"] = "red-spawn" } } } },
            ["wools"] = new List<object?>
            {
                new Dict { ["color"] = "blue", ["team"] = "blue", ["location"] = Xz(30, 2) },
            },
            ["apply_rules"] = withProtection
                ? new List<object?> { new Dict { ["region"] = "blue-prot", ["enter"] = "only-blue" } }
                : new List<object?>(),
        };
        var surface = new HashSet<(int, int)>();
        for (var x = 0; x < 34; x++) for (var z = 0; z < 4; z++) surface.Add((x, z));

        var open = Walked(Data(withProtection: false), Flat(surface), bbox: new(-5, -5, 40, 15));
        await Assert.That(open.Connected).IsTrue();

        var barred = Walked(Data(withProtection: true), Flat(surface), bbox: new(-5, -5, 40, 15));
        await Assert.That(barred.Connected).IsFalse();
        var wool = barred.Isolated.Single();
        await Assert.That(wool.Kind).IsEqualTo("wool");
        await Assert.That(wool.For).IsEqualTo("red");
        await Assert.That(barred.Message).Contains("enter rule");
    }

    [Test]
    public async Task A_teams_own_protections_are_never_its_own_fault()
    {
        // The two denials every properly wired map carries: a wool room barring its defender (enter=not-owner)
        // and a spawn protection admitting only its own team. Neither is a fault — the defender walks up to
        // its own room's border rather than onto the wool, and a team is not barred by its own protection —
        // so the verdict holds connected with both rules live.
        var regions = new Dict
        {
            ["red-spawn"] = Rect(0, 0, 4, 4),
            ["blue-spawn"] = Rect(8, 0, 12, 4),
            ["wool-room"] = Rect(28, 0, 33, 4),
        };
        var data = new Dict
        {
            ["regions"] = regions,
            ["filters"] = new Dict
            {
                ["only-red"] = new Dict { ["type"] = "team", ["team"] = "red" },
                ["only-blue"] = new Dict { ["type"] = "team", ["team"] = "blue" },
                ["not-blue"] = new Dict { ["type"] = "not", ["child"] = "only-blue" },
            },
            ["spawns"] = new List<object?>
            {
                new Dict { ["team"] = "red", ["regions"] = new List<object?> { new Dict { ["region"] = "red-spawn" } } },
                new Dict { ["team"] = "blue", ["regions"] = new List<object?> { new Dict { ["region"] = "blue-spawn" } } },
            },
            ["wools"] = new List<object?>
            {
                new Dict { ["color"] = "blue", ["team"] = "blue", ["location"] = Xz(30, 2) },
            },
            ["apply_rules"] = new List<object?>
            {
                new Dict { ["region"] = "wool-room", ["enter"] = "not-blue" },
                new Dict { ["region"] = "red-spawn", ["enter"] = "only-red" },
            },
        };
        var surface = new HashSet<(int, int)>();
        for (var x = 0; x < 34; x++) for (var z = 0; z < 4; z++) surface.Add((x, z));

        var res = Walked(data, Flat(surface), bbox: new(-5, -5, 40, 15));

        await Assert.That(res.Connected).IsTrue();
        await Assert.That(res.Isolated).IsEmpty();
    }

    [Test]
    public async Task A_defender_that_cannot_reach_its_own_wool_rooms_border_refuses()
    {
        // What a defender is asked for is the border, and it is a real question: blue's wool room sits past a
        // strip of red's protection, so blue can walk no further than x=20 while the room starts at x=30. The
        // whole-map chain holds — the surface is continuous and red may cross the strip — and only blue's own
        // walk shows the wool room it is supposed to defend standing behind ground it may not enter.
        var regions = new Dict
        {
            ["red-spawn"] = Rect(0, 0, 4, 4),
            ["blue-spawn"] = Rect(8, 0, 12, 4),
            ["red-prot"] = Rect(21, 0, 28, 4),
            ["wool-room"] = Rect(30, 0, 36, 4),
        };
        var data = new Dict
        {
            ["regions"] = regions,
            ["filters"] = new Dict
            {
                ["only-red"] = new Dict { ["type"] = "team", ["team"] = "red" },
                ["only-blue"] = new Dict { ["type"] = "team", ["team"] = "blue" },
                ["not-blue"] = new Dict { ["type"] = "not", ["child"] = "only-blue" },
            },
            ["spawns"] = new List<object?>
            {
                new Dict { ["team"] = "red", ["regions"] = new List<object?> { new Dict { ["region"] = "red-spawn" } } },
                new Dict { ["team"] = "blue", ["regions"] = new List<object?> { new Dict { ["region"] = "blue-spawn" } } },
            },
            ["wools"] = new List<object?>
            {
                new Dict { ["color"] = "blue", ["team"] = "blue", ["location"] = Xz(33, 2) },
            },
            ["apply_rules"] = new List<object?>
            {
                new Dict { ["region"] = "red-prot", ["enter"] = "only-red" },
                new Dict { ["region"] = "wool-room", ["enter"] = "not-blue" },
            },
        };
        var surface = new HashSet<(int, int)>();
        for (var x = 0; x < 37; x++) for (var z = 0; z < 4; z++) surface.Add((x, z));

        var res = Walked(data, Flat(surface), bbox: new(-5, -5, 42, 15));

        await Assert.That(res.Connected).IsFalse();
        var wool = res.Isolated.Single();
        await Assert.That(wool.Kind).IsEqualTo("wool");
        await Assert.That(wool.For).IsEqualTo("blue");
    }

    [Test]
    public async Task An_unreachable_destroyable_gates_the_verdict_like_a_wool()
    {
        // Spawn and wool sit on a connected surface; a destroyable's region sits off in the void with no
        // navigable ground anywhere near it. The author's ruling (2026-08-16): every goal gates — a match
        // whose goal nobody can approach cannot be finished, so the map refuses rather than shipping.
        var regions = new Dict
        {
            ["spawn"] = Rect(0, 0, 4, 4),
            ["destroyable"] = Rect(900, 900, 904, 904),
        };
        var data = new Dict
        {
            ["regions"] = regions,
            ["spawns"] = new List<object?> { new Dict { ["team"] = "red", ["regions"] = new List<object?> { new Dict { ["region"] = "spawn" } } } },
            ["wools"] = new List<object?> { new Dict { ["color"] = "red", ["location"] = Xz(2, 2) } },
            ["destroyables"] = new List<object?>
            {
                new Dict { ["name"] = "core", ["owner"] = "blue", ["region"] = "destroyable" },
            },
        };
        var surface = new HashSet<(int, int)>();
        for (var x = 0; x < 4; x++) for (var z = 0; z < 4; z++) surface.Add((x, z));

        var res = Walked(data, Flat(surface), bbox: new(-10, -10, 20, 20));

        await Assert.That(res.Connected).IsFalse();
        await Assert.That(res.Isolated.Select(i => i.Kind)).Contains("destroyable");
        var destroyable = res.Points.Single(p => p.Point.Kind == "destroyable");
        await Assert.That(destroyable.Component).IsEqualTo(0);   // off the navigable grid — and gating
    }

    [Test]
    public async Task A_wool_stated_outside_the_world_is_judged_at_its_source()
    {
        // A wool whose location the author never set sits far off the map, while the wool reaches players
        // from a chest in its room. Judged at the stated point it is off the ground; judged at the chest it
        // stands on the one strip of ground the spawn is on.
        var data = new Dict
        {
            ["regions"] = new Dict { ["red-spawn"] = Rect(0, 0, 4, 4) },
            ["spawns"] = new List<object?> { new Dict { ["team"] = "red", ["regions"] = new List<object?> { new Dict { ["region"] = "red-spawn" } } } },
            ["wools"] = new List<object?>
            {
                new Dict { ["color"] = "light blue", ["team"] = "blue", ["location"] = Xz(-210, -201) },
            },
            ["apply_rules"] = new List<object?>(),
        };
        var surface = new HashSet<(int, int)>();
        for (var x = 0; x < 30; x++) for (var z = 0; z < 4; z++) surface.Add((x, z));
        var sources = new List<WoolSources.Source>
        {
            new("block", "light_blue", 12, 1, 2, 1),
            new("chest", "light_blue", 25, 1, 2, 4),
            new("chest", "red", 3, 1, 2, 4),
        };

        var unmoved = Walked(data, Flat(surface), bbox: new(-5, -5, 35, 10));
        await Assert.That(unmoved.Connected).IsFalse().Because("the stated location is off the world");

        var moved = Walked(data, Flat(surface), bbox: new(-5, -5, 35, 10), woolSources: sources);
        await Assert.That(moved.Connected).IsTrue();
        var wool = moved.Points.Single(point => point.Point.Kind == "wool").Point;
        await Assert.That((wool.X, wool.Z)).IsEqualTo((25, 2)).Because("the chest of the colour, not the loose block");

        var blocksOnly = Walked(data, Flat(surface), bbox: new(-5, -5, 35, 10), woolSources: [sources[0]]);
        await Assert.That(blocksOnly.Connected).IsFalse().Because("loose wool blocks are decoration as often as a source");
    }

    [Test]
    public async Task A_wool_room_drawn_as_two_rectangles_with_a_missed_row_is_one_protection()
    {
        // The author drew blue's wool room as a union of the lane into it (x 20..22) and the room (x 24..32)
        // and missed the row between them (x 23). Blue is barred from both and can only walk to the lane's
        // mouth; that is the border of the one protection the author meant, so blue reaches it.
        var regions = new Dict
        {
            ["red-spawn"] = Rect(0, 0, 4, 4),
            ["blue-spawn"] = Rect(8, 0, 12, 4),
            ["lane"] = Rect(20, 0, 23, 4),
            ["room"] = Rect(24, -6, 33, 10),
            ["wool-room"] = new Dict { ["type"] = "union", ["children"] = new List<object?> { "lane", "room" } },
        };
        var data = new Dict
        {
            ["regions"] = regions,
            ["filters"] = new Dict
            {
                ["only-red"] = new Dict { ["type"] = "team", ["team"] = "red" },
                ["only-blue"] = new Dict { ["type"] = "team", ["team"] = "blue" },
                ["not-blue"] = new Dict { ["type"] = "not", ["child"] = "only-blue" },
            },
            ["spawns"] = new List<object?>
            {
                new Dict { ["team"] = "red", ["regions"] = new List<object?> { new Dict { ["region"] = "red-spawn" } } },
                new Dict { ["team"] = "blue", ["regions"] = new List<object?> { new Dict { ["region"] = "blue-spawn" } } },
            },
            ["wools"] = new List<object?> { new Dict { ["color"] = "blue", ["team"] = "blue", ["location"] = Xz(30, 2) } },
            ["apply_rules"] = new List<object?> { new Dict { ["region"] = "wool-room", ["enter"] = "not-blue" } },
        };
        var surface = new HashSet<(int, int)>();
        for (var x = 0; x < 20; x++) for (var z = 0; z < 4; z++) surface.Add((x, z));
        for (var x = 20; x < 24; x++) for (var z = 0; z < 4; z++) surface.Add((x, z));
        for (var x = 24; x < 33; x++) for (var z = -6; z < 10; z++) surface.Add((x, z));

        var res = Walked(data, Flat(surface), bbox: new(-5, -10, 40, 15));

        await Assert.That(res.Connected).IsTrue();
        await Assert.That(res.Isolated).IsEmpty();
    }

    [Test]
    public async Task A_wool_stated_on_its_rooms_edge_stands_in_the_room()
    {
        // The room's rectangle ends at x = 30 and the wool is stated at 30.5, so the wool's own column is past
        // the rule — columbia_ctw states all four wools that way. Blue defends it and walks up to the room.
        var data = new Dict
        {
            ["regions"] = new Dict
            {
                ["red-spawn"] = Rect(0, 0, 4, 4),
                ["blue-spawn"] = Rect(8, 0, 12, 4),
                ["wool-room"] = Rect(20, 0, 30, 4),
            },
            ["filters"] = new Dict
            {
                ["only-blue"] = new Dict { ["type"] = "team", ["team"] = "blue" },
                ["not-blue"] = new Dict { ["type"] = "not", ["child"] = "only-blue" },
            },
            ["spawns"] = new List<object?>
            {
                new Dict { ["team"] = "red", ["regions"] = new List<object?> { new Dict { ["region"] = "red-spawn" } } },
                new Dict { ["team"] = "blue", ["regions"] = new List<object?> { new Dict { ["region"] = "blue-spawn" } } },
            },
            ["wools"] = new List<object?> { new Dict { ["color"] = "blue", ["team"] = "blue", ["location"] = Xz(30.5, 2) } },
            ["apply_rules"] = new List<object?> { new Dict { ["region"] = "wool-room", ["enter"] = "not-blue" } },
        };
        var surface = new HashSet<(int, int)>();
        for (var x = 0; x < 30; x++) for (var z = 0; z < 4; z++) surface.Add((x, z));

        var res = Walked(data, Flat(surface), bbox: new(-5, -5, 40, 15));

        await Assert.That(res.Connected).IsTrue();
    }

    [Test]
    public async Task A_wool_room_above_a_spawn_bars_the_room_and_not_the_spawn_under_it()
    {
        // abstract draws its wool rooms as cuboids standing on top of the spawns and bars each team from its
        // own. The cuboid covers y 10..20; blue spawns on the ground under it, at y 1, and walks out to the
        // wool it must take. Read flat, the room would bar the spawn and leave blue nowhere to start from.
        var data = new Dict
        {
            ["regions"] = new Dict
            {
                ["blue-spawn"] = Rect(0, 0, 4, 4),
                ["red-spawn"] = Rect(26, 0, 30, 4),
                ["blue-room"] = new Dict
                {
                    ["type"] = "cuboid",
                    ["min"] = new Dict { ["x"] = -1.0, ["y"] = 10.0, ["z"] = -1.0 },
                    ["max"] = new Dict { ["x"] = 6.0, ["y"] = 20.0, ["z"] = 5.0 },
                },
            },
            ["filters"] = new Dict
            {
                ["only-blue"] = new Dict { ["type"] = "team", ["team"] = "blue" },
                ["not-blue"] = new Dict { ["type"] = "not", ["child"] = "only-blue" },
            },
            ["spawns"] = new List<object?>
            {
                new Dict { ["team"] = "blue", ["regions"] = new List<object?> { new Dict { ["region"] = "blue-spawn" } } },
                new Dict { ["team"] = "red", ["regions"] = new List<object?> { new Dict { ["region"] = "red-spawn" } } },
            },
            ["wools"] = new List<object?> { new Dict { ["color"] = "red", ["team"] = "red", ["location"] = Xz(20, 2) } },
            ["apply_rules"] = new List<object?> { new Dict { ["region"] = "blue-room", ["enter"] = "not-blue" } },
        };
        var surface = new HashSet<(int, int)>();
        for (var x = 0; x < 30; x++) for (var z = 0; z < 4; z++) surface.Add((x, z));

        var res = Walked(data, Flat(surface), bbox: new(-5, -5, 35, 10));

        await Assert.That(res.Connected).IsTrue();
        await Assert.That(res.Isolated).IsEmpty();
    }
}
