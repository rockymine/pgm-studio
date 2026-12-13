using PgmStudio.Geom;
using PgmStudio.Pgm.Derive;
using PgmStudio.Pgm.Boards;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Tests.Derive;

/// <summary>The plan read as ground someone walks: which cells a piece covers, which a build zone bridges,
/// which a water lane does not, where the enclosed voids are, and where the markers sit — all fanned to the
/// whole board.</summary>
public sealed class PlanNavTests
{
    // A ring of four pieces about a 2×2 hole, plus a build zone hanging off one side, mirrored by rot_180.
    private static BoardModel Ring()
    {
        var plan = new BoardModel { Globals = new BoardGlobals { Cell = 5, Symmetry = "rot_180", Surface = 9 } };
        plan.Pieces =
        [
            new BoardPiece { Id = "north", Role = PieceRoles.Piece, Rect = new CellRect(-2, -4, 4, 1) },
            new BoardPiece { Id = "south", Role = PieceRoles.Piece, Rect = new CellRect(-2, -1, 4, 1) },
            new BoardPiece { Id = "west",  Role = PieceRoles.Piece, Rect = new CellRect(-2, -3, 1, 2) },
            new BoardPiece { Id = "east",  Role = PieceRoles.Piece, Rect = new CellRect(1, -3, 1, 2) },
        ];
        return plan;
    }

    [Test]
    public async Task Ground_is_every_generating_piece_fanned_to_the_whole_board()
    {
        var nav = PlanNav.Of(Ring());
        // four pieces of 4+4+2+2 = 12 cells, doubled by rot_180
        await Assert.That(nav.Ground.Count).IsEqualTo(24);
        await Assert.That(nav.Bridge).IsEmpty();
        await Assert.That(nav.Navigable.Count).IsEqualTo(24);
    }

    [Test]
    public async Task An_enclosed_void_is_a_hole_and_an_open_bay_is_not()
    {
        var closed = PlanNav.Of(Ring());
        await Assert.That(closed.Holes.Count).IsEqualTo(2).Because("the ring and its orbit image");
        await Assert.That(closed.Holes[0].Count).IsEqualTo(4);

        // remove one arm and the pocket opens onto the outside, so it stops being a hole
        var cup = Ring();
        cup.Pieces = [.. cup.Pieces.Where(p => p.Id != "north")];
        await Assert.That(PlanNav.Of(cup).Holes).IsEmpty();
    }

    // Two islands with a three-cell gap and something spanning it. Unfanned, so the counts are the rects.
    private static BoardModel Strait(string? zoneKind)
    {
        var plan = new BoardModel { Globals = new BoardGlobals { Cell = 5, Symmetry = "none", Surface = 9 } };
        plan.Pieces =
        [
            new BoardPiece { Id = "left",  Role = PieceRoles.Piece, Rect = new CellRect(-4, 0, 2, 1) },
            new BoardPiece { Id = "right", Role = PieceRoles.Piece, Rect = new CellRect(1, 0, 2, 1) },
        ];
        plan.Zones = [new BoardZone { Id = "cross", Rect = new CellRect(-2, 0, 3, 1), Kind = zoneKind }];
        return plan;
    }

    [Test]
    public async Task A_build_zone_bridges_the_gap()
    {
        var nav = PlanNav.Of(Strait(null));
        await Assert.That(nav.Ground.Count).IsEqualTo(4);
        await Assert.That(nav.Bridge.Count).IsEqualTo(3);
        await Assert.That(Columns.Of(nav.Navigable).Components().Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_water_lane_does_not_bridge_it_unless_asked()
    {
        var plan = Strait(BoardZoneKinds.WaterLane);
        var nav = PlanNav.Of(plan);
        await Assert.That(nav.Bridge).IsEmpty().Because("a lane opens late, so no early journey walks it");
        await Assert.That(nav.Lane.Count).IsEqualTo(3).Because("it is still drawn");
        await Assert.That(Columns.Of(nav.Navigable).Components().Count).IsEqualTo(2).Because("the two islands stay apart");

        var opened = PlanNav.Of(plan, lanesNavigable: true);
        await Assert.That(opened.Bridge.Count).IsEqualTo(3);
        await Assert.That(Columns.Of(opened.Navigable).Components().Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_zones_declared_hole_is_void_however_it_is_covered()
    {
        var plan = Strait(null);
        plan.Zones[0].Holes = [new CellRect(-1, 0, 1, 1)];
        var nav = PlanNav.Of(plan);
        await Assert.That(nav.Navigable.Contains((-1, 0))).IsFalse().Because("the zone declares it no-build");
        await Assert.That(nav.Navigable.Contains((-2, 0))).IsTrue();
        await Assert.That(Columns.Of(nav.Navigable).Components().Count).IsEqualTo(2).Because("the hole reopens the strait");
    }

    [Test]
    public async Task Every_marker_is_fanned_and_named_by_kind()
    {
        var plan = Ring();
        plan.Placements.Spawns = [new SpawnMarker { Piece = "north", At = [1, 0] }];
        plan.Placements.Wools = [new WoolMarker { Piece = "south", At = [1, 0] }];
        var nav = PlanNav.Of(plan);

        var waypoints = nav.Waypoints().ToList();
        await Assert.That(waypoints.Count).IsEqualTo(4).Because("two markers, two orbit images");
        await Assert.That(waypoints.Count(w => w.Kind == "spawn")).IsEqualTo(2);
        await Assert.That(waypoints.Select(w => w.K).Distinct().Count()).IsEqualTo(2);
    }

    [Test]
    public async Task PieceAt_names_the_image_so_a_walk_reads_back_as_a_sequence()
    {
        var nav = PlanNav.Of(Ring());
        var names = nav.Ground.Select(c => nav.PieceAt[c]).Distinct().ToList();
        await Assert.That(names).Contains("north");
        await Assert.That(names).Contains("north#1").Because("the orbit image carries its own name");
        await Assert.That(nav.RoleOf["north"]).IsEqualTo(PieceRoles.Piece);
    }

    [Test]
    public async Task Snap_finds_the_nearest_walkable_cell_and_gives_up_past_the_radius()
    {
        var nav = PlanNav.Of(Ring());
        await Assert.That(nav.Snap((-2, -4))).IsEqualTo((-2, -4)).Because("already on ground");
        await Assert.That(nav.Snap((-1, -3))).IsNotNull().Because("a hole cell is one step off the ring");
        await Assert.That(nav.Snap((900, 900), radius: 2)).IsNull();
    }

    [Test]
    public async Task Surface_is_the_pieces_own_height_where_it_states_one()
    {
        var plan = Strait(null);
        plan.Pieces[0].Surface = 4;                      // left island sits low
        plan.Pieces[1].Surface = 12;                     // right island sits high
        var nav = PlanNav.Of(plan);

        await Assert.That(nav.SurfaceAt[(-4, 0)]).IsEqualTo(4);
        await Assert.That(nav.SurfaceAt[(1, 0)]).IsEqualTo(12);
        await Assert.That(nav.SurfaceAt[(-1, 0)]).IsEqualTo(plan.Globals.Surface)
            .Because("a build zone states no height of its own, so it takes the plan's");
    }

    [Test]
    public async Task A_piece_with_no_surface_takes_the_plans_own()
    {
        var plan = Strait(null);
        plan.Globals.Surface = 7;
        var nav = PlanNav.Of(plan);
        await Assert.That(nav.SurfaceAt.Values.Distinct()).IsEquivalentTo(new[] { 7 });
    }

    [Test]
    public async Task An_empty_plan_reads_as_nothing_rather_than_throwing()
    {
        var nav = PlanNav.Of(new BoardModel { Globals = new BoardGlobals { Cell = 5, Symmetry = "rot_180" } });
        await Assert.That(nav.Navigable).IsEmpty();
        await Assert.That(nav.Holes).IsEmpty();
        await Assert.That(nav.Waypoints()).IsEmpty();
    }

    // ── whose ground it is ──────────────────────────────────────────────────────────────────────────────
    // A lane running west to east: each team spawns at its own end and defends the room at the other, which
    // rot_180 gives the mirror of. Everything is one row, so a barred room is a wall across the only way.
    private static BoardModel Lane()
    {
        var plan = new BoardModel { Globals = new BoardGlobals { Cell = 5, Symmetry = "rot_180", Surface = 9 } };
        plan.Pieces =
        [
            new BoardPiece { Id = "home",  Role = PieceRoles.Spawn,    Rect = new CellRect(-6, -1, 2, 1) },
            new BoardPiece { Id = "road",  Role = PieceRoles.Piece,    Rect = new CellRect(-4, -1, 6, 1) },
            new BoardPiece { Id = "vault", Role = PieceRoles.WoolRoom, Rect = new CellRect(-8, -1, 2, 1) },
        ];
        return plan;   // the rule reads the pieces' roles, so no placement is needed to state it

    }

    /// <summary><b>A team is barred from the enemy's spawn and from the room it defends</b>, which are the two
    /// <c>enter</c> patterns the studio writes into every map it compiles. Its own spawn and the room it is
    /// stealing from are open, or it could neither start nor win.</summary>
    [Test]
    public async Task A_team_is_barred_from_the_enemy_spawn_and_its_own_wool_room()
    {
        var nav = PlanNav.Of(Lane());
        var barred = nav.Barred(0);
        string Named((int X, int Z) cell) => nav.PieceAt[cell];

        await Assert.That(barred.All(cell => Named(cell) is "home#1" or "vault")).IsTrue();
        await Assert.That(barred.Any(cell => Named(cell) == "home")).IsFalse();
        await Assert.That(barred.Any(cell => Named(cell) == "vault#1")).IsFalse();
    }

    /// <summary>And the mirror image is barred from the mirror rooms — the rule is the piece's orbit image,
    /// not its name.</summary>
    [Test]
    public async Task The_other_image_is_barred_from_the_other_rooms()
    {
        var nav = PlanNav.Of(Lane());

        await Assert.That(nav.Barred(1).All(cell => nav.PieceAt[cell] is "home" or "vault#1")).IsTrue();
        await Assert.That(nav.Barred(1).Count).IsEqualTo(nav.Barred(0).Count);
    }

    /// <summary><b>The narrowed ground is what that team can walk.</b> The room a team defends sits across
    /// this lane, so on the shared ground a walk runs straight through it and on the team's own it cannot
    /// stand there at all.</summary>
    [Test]
    public async Task A_teams_own_ground_has_the_rooms_it_may_not_enter_taken_out()
    {
        var nav = PlanNav.Of(Lane());
        var shared = nav.Walkable();
        var theirs = nav.For(0);
        var inVault = (-7, -1);

        await Assert.That(shared.Stand(inVault)).IsNotNull();
        await Assert.That(theirs.Stand(inVault)).IsNull();
        await Assert.That(theirs.Footprint.Count).IsEqualTo(shared.Footprint.Count - nav.Barred(0).Count);
    }
}
