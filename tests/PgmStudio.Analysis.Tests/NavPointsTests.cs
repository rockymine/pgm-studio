using PgmStudio.Minecraft.Movement;
using PgmStudio.Analysis.Playability;
using PgmStudio.Pgm;
using PgmStudio.Vocabulary;
using PgmStudio.Geom;

namespace PgmStudio.Analysis.Tests;

using Dict = Dictionary<string, object?>;

/// <summary>
/// The places a match is played between. The invariant every playability read rests on is that a wool, a
/// destroyable, a core and a control point are always among them — a goal missing here is a journey nobody
/// measures, and the read answers over the spawns alone while calling the rest of the board dead.
/// </summary>
public sealed class NavPointsTests
{
    private static readonly ColumnRect Bounds = new(-64, -64, 64, 64);

    private static Dict Xz(double x, double z) => new() { ["x"] = x, ["z"] = z };

    private static Dict Rect(double minX, double minZ, double maxX, double maxZ) => new()
    {
        ["type"] = "rectangle",
        ["min"] = Xz(minX, minZ),
        ["max"] = Xz(maxX, maxZ),
        ["bounds_2d"] = new Dict { ["min"] = Xz(minX, minZ), ["max"] = Xz(maxX, maxZ) },
    };

    private static Dict Cuboid(double minX, double minY, double minZ, double maxX, double maxY, double maxZ)
        => new()
        {
            ["type"] = "cuboid",
            ["min"] = new Dict { ["x"] = minX, ["y"] = minY, ["z"] = minZ },
            ["max"] = new Dict { ["x"] = maxX, ["y"] = maxY, ["z"] = maxZ },
            ["bounds_2d"] = new Dict { ["min"] = Xz(minX, minZ), ["max"] = Xz(maxX, maxZ) },
        };

    /// <summary>Which storey a point is on. A spawn box on a deck states its floor, and a point that carries
    /// it is the difference between walking the deck and walking the gallery twenty blocks under it.</summary>
    [Test]
    public async Task A_point_carries_the_storey_its_region_states()
    {
        var data = new Dict
        {
            ["regions"] = new Dict
            {
                ["deck-spawn"] = Cuboid(-10, 26, -10, 0, 30, 0),
                ["yard-spawn"] = Rect(4, 4, 8, 8),
                ["cairn"] = Cuboid(20, 12, 20, 24, 16, 24),
            },
            ["spawns"] = new List<object?>
            {
                new Dict { ["team"] = "red-team", ["regions"] = new List<object?> { new Dict { ["region"] = "deck-spawn" } } },
                new Dict { ["team"] = "blue-team", ["regions"] = new List<object?> { new Dict { ["region"] = "yard-spawn" } } },
            },
            ["wools"] = new List<object?>
            {
                new Dict { ["color"] = "green", ["team"] = "blue-team",
                           ["location"] = new Dict { ["x"] = 8.0, ["y"] = 41.0, ["z"] = 9.0 } },
                new Dict { ["color"] = "pink", ["team"] = "blue-team", ["location"] = Xz(2, 3) },
            },
            ["destroyables"] = new List<object?> { new Dict { ["owner"] = "red-team", ["region"] = "cairn" } },
        };

        var points = NavPoints.Of(data, RegionFootprint.ReaderOf(data), Bounds);
        int? Storey(string kind, string name)
            => points.Single(point => point.Kind == kind && point.Name == name).Y;

        await Assert.That(Storey("spawn", "red-team")).IsEqualTo(26);
        await Assert.That(Storey("wool", "green")).IsEqualTo(41);
        await Assert.That(Storey("destroyable", "red-team")).IsEqualTo(12);

        // A region that states no height names no storey, and its cell's lowest place is what it means.
        await Assert.That(Storey("spawn", "blue-team")).IsNull();
        await Assert.That(Storey("wool", "pink")).IsNull();
    }

    /// <summary>The point resolves itself against a board rather than every caller re-deciding: a stated
    /// height picks the storey nearest it, and no stated height takes the one a player walks in at.</summary>
    [Test]
    public async Task A_point_seats_itself_on_the_storey_it_names()
    {
        var ground = new WalkGround(
            new HashSet<WalkPlace> { new(4, 4, 6), new(4, 4, 26) },
            new HashSet<WalkPlace>(), ColumnRect.FromSize(0, 0, 9, 9));

        await Assert.That(new NavPoint("spawn", "red-team", "red-team", 4, 4, 24).Seat(ground))
            .IsEqualTo(new WalkPlace(4, 4, 26));
        await Assert.That(new NavPoint("spawn", "blue-team", "blue-team", 4, 4).Seat(ground))
            .IsEqualTo(new WalkPlace(4, 4, 6));
        await Assert.That(new NavPoint("spawn", "grey", "grey", 8, 8, 9).Seat(ground)).IsNull();
    }

    [Test]
    public async Task Every_kind_the_document_states_is_a_point_with_its_owner()
    {
        var data = new Dict
        {
            ["regions"] = new Dict
            {
                ["red-spawn"] = Rect(-10, -10, 0, 0),
                ["cairn"] = Rect(20, 20, 24, 24),
                ["keep"] = Rect(-30, 30, -26, 34),
            },
            ["spawns"] = new List<object?> { new Dict { ["team"] = "red-team", ["regions"] = new List<object?> { new Dict { ["region"] = "red-spawn" } } } },
            ["wools"] = new List<object?>
            {
                new Dict { ["color"] = "green", ["team"] = "blue-team", ["location"] = Xz(8, 9) },
            },
            ["destroyables"] = new List<object?>
            {
                new Dict { ["name"] = "Cairn", ["owner"] = "blue-team", ["region"] = "cairn" },
            },
            ["cores"] = new List<object?> { new Dict { ["owner"] = "blue-team", ["region"] = "keep" } },
        };

        var points = NavPoints.Of(data, RegionFootprint.ReaderOf(data), Bounds);

        await Assert.That(points.Select(point => point.Kind))
            .IsEquivalentTo(new[] { "spawn", "wool", "destroyable", "core" });
        await Assert.That(points.Where(point => point.Kind != "spawn").All(point => point.Owner == "blue-team"))
            .IsTrue();
    }

    [Test]
    public async Task A_goal_the_document_cannot_carry_is_still_a_point()
    {
        // A destroyable's region is the box the stamper built its blocks from, so one whose box is not cast
        // yet is left out of the document. The intent states where it stands from the moment it is authored.
        var data = new Dict
        {
            ["regions"] = new Dict { ["red-spawn"] = Rect(-10, -10, 0, 0) },
            ["spawns"] = new List<object?> { new Dict { ["team"] = "red-team", ["regions"] = new List<object?> { new Dict { ["region"] = "red-spawn" } } } },
        };
        List<NavPoint> declared =
        [
            new("destroyable", "Cairn", "blue-team", 19, -91),
            new("core", "blue-team", "blue-team", 30, -40),
        ];

        var points = NavPoints.Of(data, RegionFootprint.ReaderOf(data), Bounds, declared);

        await Assert.That(points.Count).IsEqualTo(3);
        await Assert.That(points.Any(point => point.Kind == "destroyable" && point.X == 19 && point.Z == -91))
            .IsTrue();
        await Assert.That(points.Any(point => point.Kind == "core" && point.X == 30 && point.Z == -40)).IsTrue();
    }

    [Test]
    public async Task A_placed_goal_wins_over_the_one_declared_beside_it()
    {
        // The document's copy has been cast onto real terrain; the declared one is where the author asked for
        // it. Both name the same goal, so only the placed one is a point.
        var data = new Dict
        {
            ["regions"] = new Dict { ["cairn"] = Rect(20, 20, 24, 24) },
            ["destroyables"] = new List<object?>
            {
                new Dict { ["name"] = "Cairn", ["owner"] = "blue-team", ["region"] = "cairn" },
            },
        };
        List<NavPoint> declared = [new("destroyable", "Cairn", "blue-team", -50, -50)];

        var points = NavPoints.Of(data, RegionFootprint.ReaderOf(data), Bounds, declared);

        await Assert.That(points.Count).IsEqualTo(1);
        await Assert.That(points[0].X).IsEqualTo(22);
    }

    [Test]
    public async Task Two_goals_of_one_name_are_told_apart_by_their_owner()
    {
        // A mirrored board names both cairns the same; they are different goals and both must be points.
        var data = new Dict { ["regions"] = new Dict() };
        List<NavPoint> declared =
        [
            new("destroyable", "Endstone Cairn", "red-team", -20, 90),
            new("destroyable", "Endstone Cairn", "blue-team", 19, -91),
        ];

        await Assert.That(NavPoints.Of(data, RegionFootprint.ReaderOf(data), Bounds, declared).Count).IsEqualTo(2);
    }

    // ── a control point is a goal, and it is the one nobody owns ─────────────────────────────────────────

    /// <summary>A document carrying hills yields one point each, seated on the capture region a player holds
    /// them from. A hill is a fifth family beside the four others, so every journey to one is measured
    /// and the ground round it does not read as dead.</summary>
    [Test]
    public async Task A_control_point_is_one_of_the_places_a_match_is_played_between()
    {
        var data = new Dict
        {
            ["regions"] = new Dict
            {
                ["red-spawn"] = Rect(-40, -40, -36, -36),
                ["centre-capture"] = Cuboid(-3, 12, -3, 3, 15, 3),
                ["east-capture"] = Cuboid(20, 12, -3, 26, 15, 3),
            },
            ["spawns"] = new List<object?> { new Dict { ["team"] = "red-team", ["regions"] = new List<object?> { new Dict { ["region"] = "red-spawn" } } } },
            ["control_points"] = new List<object?>
            {
                new Dict { ["id"] = "hill", ["capture_region"] = "centre-capture" },
                new Dict { ["id"] = "east", ["name"] = "The Quarry", ["capture_region"] = "east-capture" },
            },
        };

        var points = NavPoints.Of(data, RegionFootprint.ReaderOf(data), Bounds);
        var hills = points.Where(point => point.Kind == "point").ToList();

        await Assert.That(hills.Select(hill => hill.Name)).IsEquivalentTo(new[] { "Hill", "The Quarry" });
        // Nobody owns a hill: it belongs to whoever stands on it, so every team must simply reach it.
        await Assert.That(hills.All(hill => hill.Owner.Length == 0)).IsTrue();
        await Assert.That(hills.Single(hill => hill.Name == "Hill").Cell).IsEqualTo((0, 0));
        await Assert.That(hills.Single(hill => hill.Name == "The Quarry").Cell).IsEqualTo((23, 0));
    }

    /// <summary>A point states its pad where it states no capture volume — an imported map may carry either —
    /// so the progress region answers where the capture region is absent.</summary>
    [Test]
    public async Task A_point_carrying_only_its_pad_is_seated_on_the_pad()
    {
        var data = new Dict
        {
            ["regions"] = new Dict { ["pad"] = Rect(8, 8, 14, 14) },
            ["control_points"] = new List<object?> { new Dict { ["id"] = "hill", ["progress_region"] = "pad" } },
        };

        await Assert.That(NavPoints.Of(data, RegionFootprint.ReaderOf(data), Bounds).Single(point => point.Kind == "point").Cell)
            .IsEqualTo((11, 11));
    }

    /// <summary>PGM's own naming, which two parties have to spell identically: only an unnamed point advances
    /// the counter, so a named one between two unnamed ones does not consume a number.</summary>
    [Test]
    public async Task Only_an_unnamed_point_advances_the_counter()
    {
        await Assert.That(ControlPointNaming.Displayed(["", "The Quarry", null, "  "]))
            .IsEquivalentTo(new[] { "Hill", "The Quarry", "Hill 2", "  " });
    }

    /// <summary>A flag post is a goal: every place it stands its flag at — its point, each region it names, each
    /// post of a composite — owned as its flag is, and a flag naming a post declared beside it reads that post.</summary>
    [Test]
    public async Task Every_place_a_flag_stands_at_is_a_goal_owned_as_its_flag()
    {
        var data = new Dict
        {
            ["regions"] = new Dict { ["east-block"] = Cuboid(40, 10, 0, 40, 10, 0) },
            ["flag_posts"] = new List<object?>
            {
                new Dict { ["id"] = "red-home", ["point"] = new Dict { ["x"] = -40.5, ["y"] = 10.0, ["z"] = 0.5 } },
            },
            ["flags"] = new List<object?>
            {
                new Dict { ["id"] = "red-flag", ["owner"] = "red-team", ["post_id"] = "red-home" },
                new Dict
                {
                    ["id"] = "hill-flag", ["name"] = "Hill",
                    ["post"] = new Dict
                    {
                        ["posts"] = new List<object?>
                        {
                            new Dict { ["name"] = "Mid", ["point"] = new Dict { ["x"] = 0.5, ["y"] = 9.0, ["z"] = 0.5 } },
                            new Dict { ["name"] = "East", ["regions"] = new List<object?> { "east-block" } },
                        },
                    },
                },
            },
        };

        var flags = NavPoints.Of(data, RegionFootprint.ReaderOf(data), Bounds).Where(point => point.Kind == "flag").ToList();

        await Assert.That(flags.Select(point => (point.Name, point.Owner, point.X, point.Z, point.Y))).IsEquivalentTo(new[]
        {
            ("red-flag", "red-team", -41, 0, (int?)10),
            ("Hill", "", 0, 0, (int?)9),
            ("Hill", "", 40, 0, (int?)10),
        });
    }

    /// <summary>A score box is a goal a player stands in, seated on its region and owned by nobody.</summary>
    [Test]
    public async Task Every_score_box_is_a_goal_on_its_region()
    {
        var data = new Dict
        {
            ["regions"] = new Dict { ["red-1-score-box"] = Cuboid(30, 12, -2, 34, 15, 2) },
            ["score"] = new Dict
            {
                ["boxes"] = new List<object?> { new Dict { ["region"] = "red-1-score-box", ["filter"] = "red-team" } },
            },
        };

        var box = NavPoints.Of(data, RegionFootprint.ReaderOf(data), Bounds).Single(point => point.Kind == "scorebox");

        await Assert.That((box.Name, box.Owner, box.X, box.Z, box.Y)).IsEqualTo(("red-team score box", "", 32, 0, (int?)12));
    }
}
