using PgmStudio.Geom;
using PgmStudio.Build.Composition.Derive;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Tests.Derive;

/// <summary>A board's ground read as cells someone walks: which cells stand, which a build zone bridges,
/// where the enclosed voids are, where the markers sit, and which ground a team is barred from.</summary>
public sealed class CellNavTests
{
    internal sealed record Owner(string Id, ColumnRect Rect, string Role = PieceRoles.Piece);

    // The ground of owners at cell 5, each at image 0 and, when turned, its rot_180 copy at image 1.
    internal static BoardGround Ground(bool turned, IEnumerable<Owner> owners, IEnumerable<ColumnRect>? build = null)
    {
        var filled = new Dictionary<(int, int), (string Owner, int K)>();
        var unit = new HashSet<(int, int)>();
        foreach (var owner in owners)
        {
            foreach (var cell in Cells(owner.Rect)) { filled[cell] = (owner.Id, 0); unit.Add(cell); }
            if (!turned) continue;
            var image = ColumnRect.FromSize(-owner.Rect.MinX - owner.Rect.Width, -owner.Rect.MinZ - owner.Rect.Depth,
                owner.Rect.Width, owner.Rect.Depth);
            foreach (var cell in Cells(image)) filled[cell] = (owner.Id, 1);
        }
        var list = owners.ToList();
        return new BoardGround(5, filled, [.. (build ?? []).SelectMany(Cells)], [],
            list.Where(owner => owner.Role == PieceRoles.Spawn).Select(owner => owner.Id).ToHashSet(),
            list.Where(owner => owner.Role == PieceRoles.WoolRoom).Select(owner => owner.Id).ToHashSet(), [], unit);
    }

    private static IEnumerable<(int, int)> Cells(ColumnRect rect)
    {
        for (var x = rect.MinX; x < rect.MinX + rect.Width; x++)
            for (var z = rect.MinZ; z < rect.MinZ + rect.Depth; z++)
                yield return (x, z);
    }

    // A ring of four owners about a 2×2 hole, turned by rot_180.
    private static readonly Owner[] RingOwners =
    [
        new("north", ColumnRect.FromSize(-2, -4, 4, 1)), new("south", ColumnRect.FromSize(-2, -1, 4, 1)),
        new("west", ColumnRect.FromSize(-2, -3, 1, 2)), new("east", ColumnRect.FromSize(1, -3, 1, 2)),
    ];

    private static CellNav Ring(IEnumerable<CellPoi>? pois = null) => CellNav.Of(Ground(true, RingOwners), pois ?? []);

    [Test]
    public async Task Ground_is_every_standing_cell_at_every_image()
    {
        var nav = Ring();
        // four owners of 4+4+2+2 = 12 cells, doubled by rot_180
        await Assert.That(nav.Ground.Count).IsEqualTo(24);
        await Assert.That(nav.Bridge).IsEmpty();
        await Assert.That(nav.Navigable.Count).IsEqualTo(24);
    }

    [Test]
    public async Task An_enclosed_void_is_a_hole_and_an_open_bay_is_not()
    {
        var closed = Ring();
        await Assert.That(closed.Holes.Count).IsEqualTo(2).Because("the ring and its orbit image");
        await Assert.That(closed.Holes[0].Count).IsEqualTo(4);

        // remove one arm and the pocket opens onto the outside, so it stops being a hole
        var cup = CellNav.Of(Ground(true, RingOwners.Where(owner => owner.Id != "north")), []);
        await Assert.That(cup.Holes).IsEmpty();
    }

    [Test]
    public async Task A_build_zone_bridges_the_gap()
    {
        // Two islands with a three-cell gap and a build zone spanning it.
        var nav = CellNav.Of(Ground(false,
            [new("left", ColumnRect.FromSize(-4, 0, 2, 1)), new("right", ColumnRect.FromSize(1, 0, 2, 1))],
            [ColumnRect.FromSize(-2, 0, 3, 1)]), []);
        await Assert.That(nav.Ground.Count).IsEqualTo(4);
        await Assert.That(nav.Bridge.Count).IsEqualTo(3);
        await Assert.That(Columns.Of(nav.Navigable.Select(column => (Column)column)).Components().Count).IsEqualTo(1);
    }

    [Test]
    public async Task Every_marker_at_every_image_is_a_waypoint_named_by_kind()
    {
        var nav = Ring([new CellPoi("spawn-1", "spawn", 0, -1, -4), new CellPoi("spawn-1", "spawn", 1, 0, 3),
            new CellPoi("wool-1", "wool", 0, -1, -1), new CellPoi("wool-1", "wool", 1, 0, 0)]);

        var waypoints = nav.Waypoints().ToList();
        await Assert.That(waypoints.Count).IsEqualTo(4).Because("two markers, two orbit images");
        await Assert.That(waypoints.Count(w => w.Kind == "spawn")).IsEqualTo(2);
        await Assert.That(waypoints.Select(w => w.K).Distinct().Count()).IsEqualTo(2);
    }

    [Test]
    public async Task PieceAt_names_the_image_so_a_walk_reads_back_as_a_sequence()
    {
        var nav = Ring();
        var names = nav.Ground.Select(c => nav.PieceAt[c]).Distinct().ToList();
        await Assert.That(names).Contains("north");
        await Assert.That(names).Contains("north#1").Because("the orbit image carries its own name");
        await Assert.That(nav.RoleOf["north"]).IsEqualTo(PieceRoles.Piece);
    }

    [Test]
    public async Task Snap_finds_the_nearest_walkable_cell_and_gives_up_past_the_radius()
    {
        var nav = Ring();
        await Assert.That(nav.Snap((-2, -4), 4)).IsEqualTo((-2, -4)).Because("already on ground");
        await Assert.That(nav.Snap((-1, -3), 4)).IsNotNull().Because("a hole cell is one step off the ring");
        await Assert.That(nav.Snap((900, 900), radius: 2)).IsNull();
    }

    [Test]
    public async Task An_empty_board_reads_as_nothing_rather_than_throwing()
    {
        var nav = CellNav.Of(Ground(true, []), []);
        await Assert.That(nav.Navigable).IsEmpty();
        await Assert.That(nav.Holes).IsEmpty();
        await Assert.That(nav.Waypoints()).IsEmpty();
    }

    // ── whose ground it is ──────────────────────────────────────────────────────────────────────────────
    // A lane running west to east: each team spawns at its own end and defends the room at the other, which
    // rot_180 gives the mirror of. Everything is one row, so a barred room is a wall across the only way.
    private static CellNav Lane() => CellNav.Of(Ground(true,
    [
        new("home", ColumnRect.FromSize(-6, -1, 2, 1), PieceRoles.Spawn),
        new("road", ColumnRect.FromSize(-4, -1, 6, 1)),
        new("vault", ColumnRect.FromSize(-8, -1, 2, 1), PieceRoles.WoolRoom),
    ]), []);

    /// <summary><b>A team is barred from the enemy's spawn and from the room it defends</b>, which are the two
    /// <c>enter</c> patterns the studio writes into every map it compiles. Its own spawn and the room it is
    /// stealing from are open, or it could neither start nor win.</summary>
    [Test]
    public async Task A_team_is_barred_from_the_enemy_spawn_and_its_own_wool_room()
    {
        var nav = Lane();
        var barred = nav.Barred(0);
        string Named((int X, int Z) cell) => nav.PieceAt[cell];

        await Assert.That(barred.All(cell => Named(cell) is "home#1" or "vault")).IsTrue();
        await Assert.That(barred.Any(cell => Named(cell) == "home")).IsFalse();
        await Assert.That(barred.Any(cell => Named(cell) == "vault#1")).IsFalse();
    }

    /// <summary>And the mirror image is barred from the mirror rooms: the rule is the owner's orbit image,
    /// not its name.</summary>
    [Test]
    public async Task The_other_image_is_barred_from_the_other_rooms()
    {
        var nav = Lane();

        await Assert.That(nav.Barred(1).All(cell => nav.PieceAt[cell] is "home" or "vault#1")).IsTrue();
        await Assert.That(nav.Barred(1).Count).IsEqualTo(nav.Barred(0).Count);
    }

    /// <summary><b>The narrowed ground is what that team can walk.</b> The room a team defends sits across
    /// this lane, so on the shared ground a walk runs straight through it and on the team's own it cannot
    /// stand there at all.</summary>
    [Test]
    public async Task A_teams_own_ground_has_the_rooms_it_may_not_enter_taken_out()
    {
        var nav = Lane();
        var shared = nav.Walkable();
        var theirs = nav.For(0);
        var inVault = (-7, -1);

        await Assert.That(shared.Stand(inVault)).IsNotNull();
        await Assert.That(theirs.Stand(inVault)).IsNull();
        await Assert.That(theirs.Footprint.Count).IsEqualTo(shared.Footprint.Count - nav.Barred(0).Count);
    }
}
