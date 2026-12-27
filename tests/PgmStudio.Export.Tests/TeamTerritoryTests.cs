using PgmStudio.Build.Reading;
using PgmStudio.Analysis.Scan;
using PgmStudio.Export;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.World;

namespace PgmStudio.Export.Tests;

/// <summary>
/// The shared terrain-ownership decomposition: canonical
/// IslandDetector islands, owned by a spawn's team (else a wool's owner, else neutral), with a stored
/// IslandTeams value winning. Ids are the 1-based islands_json ids (largest island first).
/// </summary>
public sealed class TeamTerritoryTests
{
    // Big island A (100 cells, id 1) at the origin; small island B (25 cells, id 2) far away.
    private static List<Column> TwoIslands()
    {
        var f = new List<Column>();
        for (var x = 0; x < 10; x++) for (var z = 0; z < 10; z++) f.Add((x, z));
        for (var x = 50; x < 55; x++) for (var z = 0; z < 5; z++) f.Add((x, z));
        return f;
    }

    private static MapIntent TwoTeams(SpawnIntent[] spawns, WoolIntent[]? wools = null) => new()
    {
        Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
        Spawns = [.. spawns],
        Wools = wools is null ? null : [.. wools],
    };

    [Test]
    public async Task A_spawn_owns_its_island_and_anchorless_land_is_neutral()
    {
        var intent = TwoTeams([new SpawnIntent { Team = "red", Point = new Pt(5, 1, 5) }]);   // in island 1
        var owners = TeamTerritory.Assign(TwoIslands(), intent);
        await Assert.That(owners["1"]).IsEqualTo("red");
        await Assert.That(owners["2"]).IsEqualTo(TeamTerritory.Neutral);
    }

    [Test]
    public async Task A_wool_owner_takes_an_island_with_no_spawn()
    {
        var intent = TwoTeams(
            [new SpawnIntent { Team = "red", Point = new Pt(5, 1, 5) }],
            [new WoolIntent { Owner = "blue", Spawn = new Pt(52, 1, 2) }]);   // in island 2
        var owners = TeamTerritory.Assign(TwoIslands(), intent);
        await Assert.That(owners["1"]).IsEqualTo("red");
        await Assert.That(owners["2"]).IsEqualTo("blue");
    }

    [Test]
    public async Task A_stored_island_team_wins_over_the_anchor()
    {
        var intent = TwoTeams([new SpawnIntent { Team = "red", Point = new Pt(5, 1, 5) }]);
        intent.IslandTeams["1"] = "blue";       // manual override (configure)
        intent.IslandTeams["2"] = "red";
        var owners = TeamTerritory.Assign(TwoIslands(), intent);
        await Assert.That(owners["1"]).IsEqualTo("blue");
        await Assert.That(owners["2"]).IsEqualTo("red");
    }

    [Test]
    public async Task DamageAt_gives_the_team_nibble_and_neutral_off_team()
    {
        var intent = TwoTeams([new SpawnIntent { Team = "red", Point = new Pt(5, 1, 5) }]);
        var dmg = TeamTerritory.DamageAt(TwoIslands(), intent);
        await Assert.That(dmg(5, 5)).IsEqualTo(14);    // red wool/clay damage, island 1
        await Assert.That(dmg(52, 2)).IsEqualTo(-1);   // neutral island 2
        await Assert.That(dmg(999, 999)).IsEqualTo(-1); // off the footprint
    }

    // ── a thing on ground of no single team ──────────────────────────────────────────────────────────
    private static MapIntent SharedIsland() => TwoTeams(
    [
        new SpawnIntent { Team = "red", Point = new Pt(1, 1, 1), Stamp = new PieceId("spawn", "0", 0) },
        new SpawnIntent { Team = "blue", Point = new Pt(8, 1, 8), Stamp = new PieceId("spawn", "0", 1) },
    ]);

    /// <summary>On an island both teams enter, a thing's layer wears the team of the image that drew it, whichever
    /// spawn is nearer.</summary>
    [Test]
    public async Task A_thing_on_shared_ground_wears_the_team_of_its_image()
    {
        var images = new Dictionary<(string, int, int), int> { [("tower", 2, 2)] = 1, [("tower", 7, 7)] = 0 };
        var dmg = TeamTerritory.DamageAt(TwoIslands(), SharedIsland(), new HashSet<string> { "tower" }, images);

        await Assert.That(dmg("tower", 2, 2)).IsEqualTo(11);   // drawn by image 1, blue
        await Assert.That(dmg("tower", 7, 7)).IsEqualTo(14);   // drawn by image 0, red
        await Assert.That(dmg("ground", 2, 2)).IsEqualTo(14);  // red's spawn is nearer
    }

    /// <summary>Ground two teams spawn on takes the colour of the nearer spawn, so a turned map has as many blocks
    /// of one team as of the other.</summary>
    [Test]
    public async Task Ground_two_teams_share_takes_the_colour_of_the_nearer_spawn()
    {
        var plate = (from x in Enumerable.Range(-10, 20) from z in Enumerable.Range(-4, 8) select new Column(x, z)).ToList();
        var intent = TwoTeams(
        [
            new SpawnIntent { Team = "red", Point = new Pt(-7, 1, 0), Stamp = new PieceId("spawn", "0", 0) },
            new SpawnIntent { Team = "blue", Point = new Pt(7, 1, 0), Stamp = new PieceId("spawn", "0", 1) },
        ]);
        var dmg = TeamTerritory.DamageAt(plate, intent);

        await Assert.That(plate.Count(cell => dmg(cell.X, cell.Z) == 14)).IsEqualTo(80);
        await Assert.That(plate.Count(cell => dmg(cell.X, cell.Z) == 11)).IsEqualTo(80);
        await Assert.That(plate.Where(cell => dmg(cell.X, cell.Z) == 14).All(cell => dmg(-1 - cell.X, -1 - cell.Z) == 11)).IsTrue();
    }

    [Test]
    public async Task A_column_as_far_from_two_teams_stays_neutral()
    {
        var plate = (from x in Enumerable.Range(-5, 11) from z in Enumerable.Range(0, 3) select new Column(x, z)).ToList();
        var intent = TwoTeams(
        [
            new SpawnIntent { Team = "red", Point = new Pt(-3.5, 1, 1.5), Stamp = new PieceId("spawn", "0", 0) },
            new SpawnIntent { Team = "blue", Point = new Pt(4.5, 1, 1.5), Stamp = new PieceId("spawn", "0", 1) },
        ]);
        var dmg = TeamTerritory.DamageAt(plate, intent);

        await Assert.That(plate.Where(cell => cell.X == 0).Select(cell => dmg(cell.X, cell.Z))).IsEquivalentTo([-1, -1, -1]);
        await Assert.That(plate.Where(cell => cell.X != 0).All(cell => dmg(cell.X, cell.Z) == (cell.X < 0 ? 14 : 11))).IsTrue();
    }

    /// <summary>A thing cell no mirroring group drew takes the image of the spawn nearest it, and a neutral island
    /// is ground of no single team too.</summary>
    [Test]
    public async Task An_undrawn_thing_cell_takes_the_nearest_spawns_team_and_a_neutral_island_counts()
    {
        var intent = TwoTeams(
        [
            new SpawnIntent { Team = "red", Point = new Pt(5, 1, 5), Stamp = new PieceId("spawn", "0", 0) },
            new SpawnIntent { Team = "blue", Point = new Pt(60, 1, 2), Stamp = new PieceId("spawn", "0", 1) },
        ]);
        var dmg = TeamTerritory.DamageAt(TwoIslands(), intent, new HashSet<string> { "tower" }, null);

        await Assert.That(dmg("tower", 54, 2)).IsEqualTo(11);  // neutral island 2, nearest spawn is blue's
        await Assert.That(dmg("ground", 54, 2)).IsEqualTo(-1);
        await Assert.That(dmg("tower", 5, 5)).IsEqualTo(14);   // red's own island keeps red
    }

    /// <summary>An island one team owns tints a thing standing on it in that team's colour, whichever image drew it.</summary>
    [Test]
    public async Task A_thing_on_one_teams_island_wears_that_team()
    {
        var intent = TwoTeams([new SpawnIntent { Team = "red", Point = new Pt(5, 1, 5), Stamp = new PieceId("spawn", "0", 0) }]);
        var images = new Dictionary<(string, int, int), int> { [("tower", 2, 2)] = 1 };
        var dmg = TeamTerritory.DamageAt(TwoIslands(), intent, new HashSet<string> { "tower" }, images);

        await Assert.That(dmg("tower", 2, 2)).IsEqualTo(14);
    }

    // ── land more than one team enters ─────────────────────────────────────────────────────────
    /// <summary>A team per island is the arrangement the tint can state, so nothing is shared.</summary>
    [Test]
    public async Task A_board_with_a_team_on_each_island_shares_none_of_its_land()
    {
        var intent = TwoTeams(
        [
            new SpawnIntent { Team = "red", Point = new Pt(5, 1, 5) },
            new SpawnIntent { Team = "blue", Point = new Pt(52, 1, 2) },
        ]);

        await Assert.That(TeamTerritory.Shared(TwoIslands(), intent)).IsEmpty();
    }

    /// <summary>Two spawns of one team on one island is still one team's land — the question is how many
    /// teams enter it, not how many doors they come through.</summary>
    [Test]
    public async Task Two_spawns_of_one_team_do_not_share_an_island()
    {
        var intent = TwoTeams(
        [
            new SpawnIntent { Team = "red", Point = new Pt(1, 1, 1) },
            new SpawnIntent { Team = "red", Point = new Pt(8, 1, 8) },
        ]);

        await Assert.That(TeamTerritory.Shared(TwoIslands(), intent)).IsEmpty();
    }

    [Test]
    [Arguments(null)]
    [Arguments("blue")]
    public async Task One_island_both_teams_enter_is_shared_whoever_it_is_assigned_to(string? assigned)
    {
        var intent = TwoTeams(
        [
            new SpawnIntent { Team = "red", Point = new Pt(1, 1, 1) },
            new SpawnIntent { Team = "blue", Point = new Pt(8, 1, 8) },
        ]);
        if (assigned is not null) intent.IslandTeams["1"] = assigned;

        var shared = TeamTerritory.Shared(TwoIslands(), intent);

        await Assert.That(shared.Count).IsEqualTo(100);
        await Assert.That(shared.Contains(8, 8)).IsTrue();
    }

    /// <summary>A team the document never declared is not a team, so a spawn carrying one cannot make an
    /// island shared — the ownership itself resolves such a spawn to neutral.</summary>
    [Test]
    public async Task A_spawn_of_an_undeclared_team_does_not_share_an_island()
    {
        var intent = TwoTeams(
        [
            new SpawnIntent { Team = "red", Point = new Pt(1, 1, 1) },
            new SpawnIntent { Team = "green", Point = new Pt(8, 1, 8) },
        ]);

        await Assert.That(TeamTerritory.Shared(TwoIslands(), intent)).IsEmpty();
    }

    [Test]
    public async Task Islands_are_numbered_as_the_stored_islands_are()
    {
        // Islands of 4, 9, 9 and 1 cells, two of them touching only at a corner of a third.
        List<Column> footprint =
        [
            .. Square(40, 0, 2), .. Square(0, 0, 3), .. Square(20, 0, 3), (60, 60), .. Square(80, 0, 2), .. Square(82, 2, 2),
        ];
        foreach (var island in IslandDetector.Detect(footprint, minIslandSize: 1))
        {
            var inside = footprint.First(cell =>
                Polygon.Contains(island.Rings[0], cell.X + 0.5, cell.Z + 0.5));
            var owners = TeamTerritory.Assign(footprint,
                TwoTeams([new SpawnIntent { Team = "red", Point = new Pt(inside.X, 1, inside.Z) }]));

            await Assert.That(owners.Single(owner => owner.Value == "red").Key).IsEqualTo(island.Id.ToString());
        }

        static IEnumerable<Column> Square(int x, int z, int side) =>
            from dx in Enumerable.Range(0, side) from dz in Enumerable.Range(0, side) select new Column(x + dx, z + dz);
    }
}
