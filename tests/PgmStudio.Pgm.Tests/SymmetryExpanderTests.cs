using PgmStudio.World;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Intent;

namespace PgmStudio.Pgm.Tests;

using Dict = Dictionary<string, object?>;
using PgmStudio.Geom;

/// <summary>
/// Orbit-fill (declarative authoring §4): the author states one orbit unit + a symmetry, and
/// <see cref="SymmetryExpander"/> rotates/reflects it onto the other teams (in <see cref="MapIntent.Teams"/>
/// list order). Asserts the geometry, the team remapping, author-override precedence, and that the filled
/// units still satisfy the generator's mirror property end-to-end.
/// </summary>
public sealed class SymmetryExpanderTests
{
    private static List<TeamDef> FourTeams() =>
    [
        new() { Id = "red-team", Color = "red", Name = "Red" },
        new() { Id = "blue-team", Color = "blue", Name = "Blue" },
        new() { Id = "green-team", Color = "green", Name = "Green" },
        new() { Id = "yellow-team", Color = "yellow", Name = "Yellow" },
    ];

    private static List<TeamDef> TwoTeams() =>
    [
        new() { Id = "red-team", Color = "red", Name = "Red" },
        new() { Id = "blue-team", Color = "blue", Name = "Blue" },
    ];

    [Test]
    public async Task No_symmetry_is_a_passthrough()
    {
        var intent = new MapIntent { Teams = TwoTeams(), Spawns = [new SpawnIntent { Team = "red-team", X = 1, Z = 3, Height = new Height.Absolute(2) }] };
        var outp = SymmetryExpander.Expand(intent);
        await Assert.That(outp.Spawns.Count).IsEqualTo(1);
        await Assert.That(ReferenceEquals(outp, intent)).IsTrue();
    }

    [Test]
    public async Task Rot90_fills_four_spawns_in_orbit_order()
    {
        var intent = new MapIntent
        {
            Teams = FourTeams(),
            Symmetry = new Fold(FoldMode.Rot90),
            Spawns = [new SpawnIntent { Team = "red-team", X = 10, Z = 10, Height = new Height.Absolute(12), Protection = [new Rectangle(0, 0, 20, 20)], Turn = 0 }],
        };
        var outp = SymmetryExpander.Expand(intent);

        await Assert.That(outp.Spawns.Count).IsEqualTo(4);
        // CCW rotation about origin: (10,10) → (-10,10) → (-10,-10) → (10,-10)
        var blue = outp.Spawns.First(s => s.Team == "blue-team").Point;
        await Assert.That(blue.X).IsEqualTo(-10.0); await Assert.That(blue.Z).IsEqualTo(10.0); await Assert.That(blue.Y).IsEqualTo(12.0);
        var green = outp.Spawns.First(s => s.Team == "green-team").Point;
        await Assert.That(green.X).IsEqualTo(-10.0); await Assert.That(green.Z).IsEqualTo(-10.0);
        var yellow = outp.Spawns.First(s => s.Team == "yellow-team").Point;
        await Assert.That(yellow.X).IsEqualTo(10.0); await Assert.That(yellow.Z).IsEqualTo(-10.0);
        // yaw rotates with the unit (0 → 90 at the first quarter turn)
        await Assert.That(outp.Spawns.First(s => s.Team == "blue-team").Turn).IsEqualTo(90.0);
        // protection rect is carried + transformed
        await Assert.That(outp.Spawns.First(s => s.Team == "blue-team").Protection.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Mirror_x_reflects_point_and_yaw()
    {
        var intent = new MapIntent
        {
            Teams = TwoTeams(),
            Symmetry = new Fold(FoldMode.MirrorX),
            Spawns = [new SpawnIntent { Team = "red-team", X = 10, Z = 4, Height = new Height.Absolute(8), Turn = 90 }],
        };
        var outp = SymmetryExpander.Expand(intent);

        await Assert.That(outp.Spawns.Count).IsEqualTo(2);
        var blue = outp.Spawns.First(s => s.Team == "blue-team").Point;
        await Assert.That(blue.X).IsEqualTo(-10.0); await Assert.That(blue.Z).IsEqualTo(4.0); await Assert.That(blue.Y).IsEqualTo(8.0);
        // facing -X (yaw 90) mirrored across the X-normal plane → facing +X (yaw 270)
        await Assert.That(outp.Spawns.First(s => s.Team == "blue-team").Turn).IsEqualTo(270.0);
    }

    [Test]
    [Arguments("rot_90", RidgeAxis.AlongZ)]
    [Arguments("rot_180", RidgeAxis.AlongX)]
    public async Task A_ridge_a_room_states_turns_with_its_copy(string mode, RidgeAxis copied)
    {
        var house = new RoomHouse { Wings = [new AuthoredWing([[10, 4], [17, 11]], new WingSpec(Ridge: RidgeAxis.AlongX))] };
        var outp = SymmetryExpander.Expand(new MapIntent
        {
            Teams = FoldModes.Asked(mode).Order() == 4 ? FourTeams() : TwoTeams(),
            Symmetry = new Fold(FoldModes.Asked(mode)),
            Spawns = [new SpawnIntent { Team = "red-team", X = 14, Z = 8, Height = new Height.Absolute(8), House = house }],
            Wools = [new WoolIntent { Owner = "red-team", Spawn = WoolSpawnIntent.At(new Pt(14, 8, 8)), House = house }],
        });

        await Assert.That(outp.Spawns.Single(s => s.Team == "blue-team").House!.Wings[0].Spec.Ridge).IsEqualTo(copied);
        await Assert.That(outp.Wools!.Single(w => w.Owner == "blue-team").House!.Wings[0].Spec.Ridge).IsEqualTo(copied);
    }

    [Test]
    [Arguments("mirror_x", true)]
    [Arguments("mirror_z", true)]
    [Arguments("rot_180", false)]
    public async Task A_filled_room_says_whether_the_orbit_reflected_it(string mode, bool reflects)
    {
        var intent = new MapIntent
        {
            Teams = TwoTeams(),
            Symmetry = new Fold(FoldModes.Asked(mode)),
            Spawns = [new SpawnIntent { Team = "red-team", X = 10, Z = 4, Height = new Height.Absolute(8) }],
            Wools = [new WoolIntent { Owner = "red-team", Spawn = WoolSpawnIntent.At(new Pt(12, 8, 6)) }],
        };
        var outp = SymmetryExpander.Expand(intent);

        await Assert.That(outp.Spawns.Single(s => s.Team == "red-team").Reflected).IsFalse();
        await Assert.That(outp.Spawns.Single(s => s.Team == "blue-team").Reflected).IsEqualTo(reflects);
        await Assert.That(outp.Wools!.Single(w => w.Owner == "blue-team").Reflected).IsEqualTo(reflects);
    }

    [Test]
    public async Task Region_orbit_keeps_block_centre_points_and_integer_grid_rects()
    {
        // Corpus convention (verified against PGM RectangleRegion/PointRegion + the 350-map corpus):
        // rectangle bounds live on the 1×1 block grid (integers); a spawn POINT sits at the block centre
        // (x.5). The orbit must keep each — the point keeps its half (rounding it to an integer would shift
        // it off its block), and the rectangle stays integer and covers the same 20×50 extent, mirrored.
        var intent = new MapIntent
        {
            Teams = TwoTeams(),
            Symmetry = new Fold(FoldMode.MirrorX),
            Spawns = [new SpawnIntent { Team = "red-team", X = 10.5, Z = 4.5, Height = new Height.Absolute(8), Protection = [new Rectangle(2, 5, 22, 55)] }],
        };
        var outp = SymmetryExpander.Expand(intent);

        var blue = outp.Spawns.First(s => s.Team == "blue-team");
        await Assert.That(blue.Point.X).IsEqualTo(-10.5); await Assert.That(blue.Point.Z).IsEqualTo(4.5);
        var p = blue.Protection[0];
        await Assert.That(p.Bounds.MinX).IsEqualTo(-22.0); await Assert.That(p.Bounds.MaxX).IsEqualTo(-2.0);   // mirrored, integer
        await Assert.That(p.Bounds.MinZ).IsEqualTo(5.0); await Assert.That(p.Bounds.MaxZ).IsEqualTo(55.0);
        await Assert.That(p.Bounds.MaxX - p.Bounds.MinX).IsEqualTo(20.0);                                        // 20×50 preserved
        await Assert.That(p.Bounds.MaxZ - p.Bounds.MinZ).IsEqualTo(50.0);
    }

    [Test]
    public async Task Multi_rect_protection_orbits_every_rect()
    {
        // a two-rect protection footprint under mirror_x: both rects must reflect onto the partner team
        var intent = new MapIntent
        {
            Teams = TwoTeams(),
            Symmetry = new Fold(FoldMode.MirrorX),
            Spawns = [new SpawnIntent { Team = "red-team", X = 10, Z = 4, Height = new Height.Absolute(8), Protection = [new Rectangle(2, 0, 12, 10), new Rectangle(12, 0, 18, 6)] }],
        };
        var outp = SymmetryExpander.Expand(intent);

        var blue = outp.Spawns.First(s => s.Team == "blue-team");
        await Assert.That(blue.Protection.Count).IsEqualTo(2);
        // each rect reflected across the X-normal (x→-x), order preserved, extent kept
        await Assert.That(blue.Protection[0].Bounds.MinX).IsEqualTo(-12.0); await Assert.That(blue.Protection[0].Bounds.MaxX).IsEqualTo(-2.0);
        await Assert.That(blue.Protection[1].Bounds.MinX).IsEqualTo(-18.0); await Assert.That(blue.Protection[1].Bounds.MaxX).IsEqualTo(-12.0);
    }

    [Test]
    public async Task Multi_rect_room_orbits_every_rect()
    {
        var intent = new MapIntent
        {
            Teams = TwoTeams(),
            Symmetry = new Fold(FoldMode.MirrorX),
            Wools =
            [
                new WoolIntent { Owner = "red-team", Color = "red", Protection = [new Rectangle(0, 0, 10, 10), new Rectangle(10, 0, 16, 6)], Spawn = WoolSpawnIntent.At(new Pt(5, 5, 5)),
                    Monuments = [new MonumentIntent { Team = "blue-team", Location = new(5, 1, 5) }] },
            ],
        };
        var outp = SymmetryExpander.Expand(intent);

        var blueWool = outp.Wools!.First(w => w.Owner == "blue-team");
        await Assert.That(blueWool.Protection.Count).IsEqualTo(2);
        await Assert.That(blueWool.Protection[0].Bounds.MinX).IsEqualTo(-10.0); await Assert.That(blueWool.Protection[0].Bounds.MaxX).IsEqualTo(0.0);
        await Assert.That(blueWool.Protection[1].Bounds.MinX).IsEqualTo(-16.0); await Assert.That(blueWool.Protection[1].Bounds.MaxX).IsEqualTo(-10.0);
    }

    [Test]
    public async Task Author_override_is_not_overwritten()
    {
        var intent = new MapIntent
        {
            Teams = TwoTeams(),
            Symmetry = new Fold(FoldMode.MirrorX),
            Spawns =
            [
                new SpawnIntent { Team = "red-team", X = 10, Z = 4, Height = new Height.Absolute(8) },
                new SpawnIntent { Team = "blue-team", X = -3, Z = -7, Height = new Height.Absolute(9) },   // hand-placed, not the mirror
            ],
        };
        var outp = SymmetryExpander.Expand(intent);

        await Assert.That(outp.Spawns.Count).IsEqualTo(2);
        var blue = outp.Spawns.First(s => s.Team == "blue-team").Point;
        await Assert.That(blue.X).IsEqualTo(-3.0); await Assert.That(blue.Y).IsEqualTo(9.0); await Assert.That(blue.Z).IsEqualTo(-7.0);
    }

    [Test]
    public async Task Wool_orbit_remaps_owner_and_capturing_team()
    {
        var intent = new MapIntent
        {
            Teams = TwoTeams(),
            Symmetry = new Fold(FoldMode.MirrorX),
            Wools =
            [
                new WoolIntent
                {
                    Owner = "red-team", Color = "red",
                    Protection = [new Rectangle(0, 0, 10, 10)], Spawn = WoolSpawnIntent.At(new Pt(5, 5, 5)),
                    Monuments = [new MonumentIntent { Team = "blue-team", Location = new(5, 1, 5) }],
                },
            ],
        };
        var outp = SymmetryExpander.Expand(intent);

        await Assert.That(outp.Wools!.Count).IsEqualTo(2);
        var blueWool = outp.Wools!.First(w => w.Owner == "blue-team");
        // room reflected across the X-normal: x→-x
        await Assert.That(blueWool.Protection[0].Bounds.MinX).IsEqualTo(-10.0); await Assert.That(blueWool.Protection[0].Bounds.MaxX).IsEqualTo(0.0);
        // the wool's spawn is the middle of its pad, a point; its monument names a block, and block 5 lands on block -6
        await Assert.That(blueWool.Spawn.X).IsEqualTo(-5.0);
        // the capturer shifts by the same orbit step: blue captured red's wool, so red captures blue's
        await Assert.That(blueWool.Monuments.Count).IsEqualTo(1);
        await Assert.That(blueWool.Monuments[0].Team).IsEqualTo("red-team");
        await Assert.That(blueWool.Monuments[0].Location.X).IsEqualTo(-6.0);
        // orbit copy defaults its colour to the new owner team (empty slug → owner colour)
        await Assert.That(blueWool.Color).IsEqualTo("");
    }

    [Test]
    public async Task Filled_spawns_satisfy_the_mirror_property_end_to_end()   // generate → categorize recovers it
    {
        var doc = new Dict
        {
            ["teams"] = new List<object?>(), ["regions"] = new Dict(), ["filters"] = new Dict(),
            ["spawns"] = new List<object?>(), ["apply_rules"] = new List<object?>(),
        };
        var intent = new MapIntent
        {
            Teams = FourTeams(), MaxPlayers = 12,
            Symmetry = new Fold(FoldMode.Rot90),
            Spawns = [new SpawnIntent { Team = "red-team", X = 10, Z = 10, Height = new Height.Absolute(12), Protection = [new Rectangle(0, 0, 20, 20)] }],
        };
        IntentGenerator.Apply(doc, intent);

        var facets = RegionCategorizer.DeriveFacets(doc);
        foreach (var slug in new[] { "red", "blue", "green", "yellow" })
        {
            await Assert.That(facets[$"{slug}-spawn-point"].Category).IsEqualTo("spawn");
            await Assert.That(facets[$"{slug}-spawn"].Subtype).IsEqualTo("protection");
        }
        await Assert.That(((List<object?>)doc["spawns"]!).Count).IsEqualTo(4);
    }

    [Test]
    public async Task Synthesizes_teams_from_symmetry_when_none_listed()
    {
        // author states only symmetry + one spawn, no teams — rot_90 → 4 palette teams, anchored to "red"
        var intent = new MapIntent
        {
            Symmetry = new Fold(FoldMode.Rot90),
            Spawns = [new SpawnIntent { Team = "red", X = 10, Z = 10, Height = new Height.Absolute(12) }],
        };
        var outp = SymmetryExpander.Expand(intent);

        await Assert.That(outp.Teams!.Count).IsEqualTo(4);
        await Assert.That(outp.Teams!.Select(t => t.Color)).IsEquivalentTo(new[] { "red", "blue", "green", "yellow" });
        await Assert.That(outp.Teams![0].Id).IsEqualTo("red");          // anchored to the authored spawn's id
        await Assert.That(outp.Spawns.Count).IsEqualTo(4);               // orbit-filled onto the synthesized teams
        await Assert.That(outp.Spawns.Select(s => s.Team)).Contains("blue-team");   // synthesized teams get the -team suffix
    }

    [Test]
    public async Task Mirror_synthesizes_two_teams()
    {
        var intent = new MapIntent
        {
            Symmetry = new Fold(FoldMode.MirrorX),
            Spawns = [new SpawnIntent { Team = "red", X = 8, Z = 8, Height = new Height.Absolute(9) }],
        };
        var outp = SymmetryExpander.Expand(intent);
        await Assert.That(outp.Teams!.Count).IsEqualTo(2);
        await Assert.That(outp.Teams!.Select(t => t.Color)).IsEquivalentTo(new[] { "red", "blue" });
    }

    [Test]
    public async Task Build_areas_orbit_and_dedup()
    {
        // one off-centre rect under mirror_x → its mirror is added (2 total)
        var intent = new MapIntent
        {
            Teams = TwoTeams(),
            Symmetry = new Fold(FoldMode.MirrorX),
            Build = new BuildIntent { MaxHeight = 64, Areas = [new Rectangle(2, 0, 12, 10)] },
        };
        var outp = SymmetryExpander.Expand(intent);
        await Assert.That(outp.Build!.Areas.Count).IsEqualTo(2);
        await Assert.That(outp.Build!.MaxHeight).IsEqualTo(64);
        await Assert.That(outp.Build!.Areas.Any(r => r.Bounds.MinX == -12.0 && r.Bounds.MaxX == -2.0)).IsTrue();
    }

    [Test]
    public async Task Build_holes_orbit_with_the_areas()
    {
        var intent = new MapIntent
        {
            Teams = TwoTeams(),
            Symmetry = new Fold(FoldMode.MirrorX),
            Build = new BuildIntent { Areas = [new Rectangle(2, 0, 12, 10)], Holes = [new Rectangle(4, 2, 6, 4)] },
        };
        var outp = SymmetryExpander.Expand(intent);
        await Assert.That(outp.Build!.Areas.Count).IsEqualTo(2);
        await Assert.That(outp.Build!.Holes.Count).IsEqualTo(2);
        await Assert.That(outp.Build!.Holes.Any(r => r.Bounds.MinX == -6.0 && r.Bounds.MaxX == -4.0)).IsTrue();
    }

    [Test]
    public async Task Centre_symmetric_build_area_dedups_to_one()
    {
        // a rect centred on the mirror axis maps onto itself → no duplicate
        var intent = new MapIntent
        {
            Teams = TwoTeams(),
            Symmetry = new Fold(FoldMode.MirrorX),
            Build = new BuildIntent { Areas = [new Rectangle(-10, 0, 10, 20)] },
        };
        var outp = SymmetryExpander.Expand(intent);
        await Assert.That(outp.Build!.Areas.Count).IsEqualTo(1);
    }

    [Test]
    [Arguments(FoldMode.Rot180)]
    [Arguments(FoldMode.Rot90)]
    public async Task A_copied_spawner_between_a_block_and_an_edge_drops_at_the_image_of_the_drop(FoldMode mode)
    {
        var fold = new Fold(mode);
        var intent = new MapIntent
        {
            Teams = TwoTeams(),
            Symmetry = fold,
            Spawns = [new SpawnIntent { Team = "red-team", X = 10, Z = 4, Height = new Height.Absolute(8) }],
            Spawners = [new SpawnerIntent { Id = "iron", X = 33.5, Z = 60, Height = new Height.Absolute(12) }],
        };

        var spawners = SymmetryExpander.Expand(intent).Spawners!;
        var (x, z) = SpawnerGenerator.Drop(spawners[0].X, spawners[0].Z);

        for (var k = 1; k < spawners.Count; k++)
        {
            var image = new Pt(x, 12, z).Image(fold, k);
            await Assert.That(SpawnerGenerator.Drop(spawners[k].X, spawners[k].Z)).IsEqualTo((image.X, image.Z));
        }
        await Assert.That(spawners.Count).IsEqualTo(fold.Order);
        await Assert.That(SymmetryExpander.FillSpawners(spawners, fold)!.Count).IsEqualTo(fold.Order);
    }

    [Test]
    public async Task A_copied_spawner_takes_a_name_no_other_has()
    {
        var spawners = SymmetryExpander.FillSpawners(
        [
            new SpawnerIntent { Id = "iron", X = 20, Z = 6, Height = new Height.Absolute(12) },
            new SpawnerIntent { Id = "iron-2", X = 30, Z = 8, Height = new Height.Absolute(12) },
        ], new Fold(FoldMode.Rot180))!;

        await Assert.That(spawners.Count).IsEqualTo(4);
        await Assert.That(spawners.Select(spawner => spawner.Id).Distinct().Count()).IsEqualTo(4);
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task A_spawner_stated_once_stands_on_both_sides(bool stated)
    {
        var intent = new MapIntent
        {
            Teams = TwoTeams(),
            Symmetry = new Fold(FoldMode.Rot180),
            Spawns = stated
                ? [new SpawnIntent { Team = "red-team", X = 10, Z = 4, Height = new Height.Absolute(8) }]
                : [new SpawnIntent { Team = "red-team", X = 10, Z = 4, Height = new Height.Absolute(8) }, new SpawnIntent { Team = "blue-team", X = -10, Z = -4, Height = new Height.Absolute(8) }],
            Spawners = [new SpawnerIntent { Id = "iron", X = 20, Z = 6, Height = new Height.Absolute(12), Drops = [new SpawnerDrop("iron ingot")] }],
        };

        var once = SymmetryExpander.Expand(intent);
        var twice = SymmetryExpander.Expand(once);

        await Assert.That(once.Spawners!.Count).IsEqualTo(2);
        await Assert.That(twice.Spawners!.Count).IsEqualTo(2);
    }

}
