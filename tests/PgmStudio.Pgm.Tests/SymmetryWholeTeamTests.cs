using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Pgm.Tests;

/// <summary>A team stating none of a kind has every piece of the team that does, each under the name of its side.</summary>
public sealed class SymmetryWholeTeamTests
{
    private static readonly List<TeamDef> Two = [Team("red"), Team("blue")];
    private static readonly List<TeamDef> Four = [Team("red"), Team("blue"), Team("green"), Team("yellow")];

    private static TeamDef Team(string color) => new() { Id = $"{color}-team", Color = color, Name = TeamPalette.Label(color) };

    private static MapIntent Expanded(MapIntent stated, FoldMode mode = FoldMode.Rot180, List<TeamDef>? teams = null) =>
        SymmetryExpander.Expand(stated with { Teams = teams ?? Two, Symmetry = new Fold(mode) });

    private static WoolIntent Wool(string color, double x, string owner = "red-team") =>
        new() { Owner = owner, Color = color, Spawn = new Pt(x, 12, 40) };

    private static ControlPointIntent Point(string name, double x) => new() { Name = name, Anchor = new Pt(x, 12, 10) };

    [Test]
    public async Task Every_piece_a_team_owns_is_laid_for_the_team_left_out()
    {
        var played = Expanded(new MapIntent
        {
            Spawns = [new SpawnIntent { Team = "red-team", Point = new Pt(0, 12, 60) }, new SpawnIntent { Team = "red-team", Point = new Pt(9, 12, 60) }],
            Wools = [Wool("red", 20), Wool("lime", -20)],
            Destroyables = [new DestroyableIntent { Owner = "red-team", Name = "Red Monument", Anchor = new Pt(30, 12, 30) },
                            new DestroyableIntent { Owner = "red-team", Name = "Red Monument 2", Anchor = new Pt(-30, 12, 30) }],
            Cores = [new CoreIntent { Owner = "red-team", Anchor = new Pt(40, 12, 40) }, new CoreIntent { Owner = "red-team", Anchor = new Pt(-40, 12, 40) }],
            Flags = [new FlagIntent { Team = "red-team", Name = "Red Flag" }, new FlagIntent { Team = "red-team", Name = "Red Banner" }],
            ScoreBoxes = [new ScoreBoxIntent { Team = "red-team", Box = new BlockCuboid(10, 9, 70, 13, 12, 73) },
                          new ScoreBoxIntent { Team = "red-team", Box = new BlockCuboid(20, 9, 70, 23, 12, 73) }],
        });

        await Assert.That(played.Spawns.Count(spawn => spawn.Team == "blue-team")).IsEqualTo(2);
        await Assert.That(played.Wools!.Where(wool => wool.Owner == "blue-team").Select(wool => wool.Spawn.X)).IsEquivalentTo(new[] { -20d, 20d });
        await Assert.That(played.Destroyables!.Where(goal => goal.Owner == "blue-team").Select(goal => goal.Name)).IsEquivalentTo(new[] { "Blue Monument", "Blue Monument 2" });
        await Assert.That(played.Cores!.Count(core => core.Owner == "blue-team")).IsEqualTo(2);
        await Assert.That(played.Flags!.Where(flag => flag.Team == "blue-team").Select(flag => flag.Name)).IsEquivalentTo(new[] { "Blue Flag", "Blue Banner" });
        await Assert.That(played.ScoreBoxes!.Count(box => box.Team == "blue-team")).IsEqualTo(2);
    }

    [Test]
    public async Task Each_of_four_teams_has_every_piece()
        => await Assert.That(Expanded(new MapIntent { Wools = [Wool("red", 20), Wool("lime", -20)] }, FoldMode.Rot90, Four).Wools!
            .CountBy(wool => wool.Owner).Select(owner => owner.Value)).IsEquivalentTo(new[] { 2, 2, 2, 2 });

    [Test]
    public async Task A_team_stating_one_piece_of_a_kind_keeps_only_that_one()
    {
        var played = Expanded(new MapIntent { Wools = [Wool("red", 20), Wool("lime", -20), Wool("blue", 5, "blue-team")] });
        await Assert.That(played.Wools!.Count(wool => wool.Owner == "blue-team")).IsEqualTo(1);
    }

    [Test]
    public async Task No_two_wools_of_a_filled_map_share_a_colour()
    {
        var wools = Expanded(new MapIntent { Wools = [Wool("red", 20), Wool("orange", -20), Wool("blue", 0)] }).Wools!;
        var colors = wools.Select(wool => wool.Color.Length > 0 ? wool.Color : Two.Single(team => team.Id == wool.Owner).Color).ToList();
        await Assert.That(colors.Distinct().Count()).IsEqualTo(6);
    }

    [Test]
    public async Task A_structure_stated_once_stands_on_both_sides()
    {
        var structures = Expanded(new MapIntent
        {
            Structures = new StructureIntent
            {
                Walls = [new WallStructure([[10, 30], [16, 30]], 12, Id: "gate")],
                Chests = [new ChestMarker(11, 33, EdgeWords.North), new ChestMarker(12, 33, EdgeWords.North)],
                IronCubes = [new IronCube(20, 40, true)],
                RedstoneLines = [new RedstoneLine(10, 50, 14, 50)],
            },
        }).Structures!;

        await Assert.That(structures.Walls.Count).IsEqualTo(2);
        await Assert.That(structures.Walls[1].Corners()).IsEquivalentTo(new[] { (-10, -30), (-16, -30) });
        await Assert.That(structures.Walls[1].Id).IsEqualTo("");
        await Assert.That(structures.Walls[1].Stamp).IsEqualTo(structures.Walls[0].Stamp.At(1));
        await Assert.That(structures.Chests.Skip(2).Select(chest => (chest.X, chest.Z, chest.Facing)))
            .IsEquivalentTo(new[] { (-12, -34, EdgeWords.South), (-13, -34, EdgeWords.South) }).Because("a double chest stays double");
        await Assert.That((structures.IronCubes[1].MinX, structures.IronCubes[1].MinZ)).IsEqualTo((-23, -43));
        await Assert.That(structures.RedstoneLines[1] with { Stamp = default }).IsEqualTo(new RedstoneLine(-11, -51, -15, -51));
    }

    [Test]
    public async Task A_structure_stated_on_both_sides_is_not_doubled()
    {
        var structures = Expanded(new MapIntent
        {
            Structures = new StructureIntent
            {
                Walls = [new WallStructure([[10, 30], [16, 30]], 12), new WallStructure([[-16, -30], [-10, -30]], 12)],
                Chests = [new ChestMarker(11, 33, EdgeWords.North), new ChestMarker(-11, -33, EdgeWords.South)],
            },
        }).Structures!;

        await Assert.That(structures.Walls.Count).IsEqualTo(2);
        await Assert.That(structures.Chests.Count).IsEqualTo(2).Because("the stated one is a block off the image");
    }

    [Test]
    public async Task A_structure_whose_image_was_taken_out_stays_alone()
        => await Assert.That(Expanded(new MapIntent
        {
            Structures = new StructureIntent { Chests = [new ChestMarker(11, 33, EdgeWords.North, new PieceId(PieceKinds.Chest, "added-1", 0))] },
        }).Structures!.Chests.Count).IsEqualTo(1);

    [Test]
    public async Task Filling_a_filled_map_adds_nothing()
    {
        var once = Expanded(new MapIntent
        {
            Wools = [Wool("red", 20), Wool("lime", -20)], ControlPoints = [Point("East Barrow", 40)],
            Structures = new StructureIntent { Walls = [new WallStructure([[10, 30], [16, 30]], 12)] },
        });
        var twice = SymmetryExpander.Expand(once);

        await Assert.That((twice.Wools!.Count, twice.ControlPoints!.Count, twice.Structures!.Walls.Count)).IsEqualTo((4, 2, 2));
    }

    [Test]
    [Arguments(FoldMode.Rot180, "East Barrow", "West Barrow")]
    [Arguments(FoldMode.MirrorX, "the east barrow", "the west barrow")]
    [Arguments(FoldMode.MirrorZ, "East Barrow", "East Barrow 2")]
    [Arguments(FoldMode.Rot180, "Red Hill", "Blue Hill")]
    [Arguments(FoldMode.Rot180, "Eastern Barrow", "Eastern Barrow 2")]
    public async Task The_image_of_a_point_takes_the_name_of_its_side(FoldMode mode, string stated, string image)
        => await Assert.That(Expanded(new MapIntent { ControlPoints = [Point(stated, 40)] }, mode).ControlPoints!.Select(point => point.Name))
            .IsEquivalentTo(new[] { stated, image });

    [Test]
    public async Task A_name_the_map_states_already_is_not_given_to_an_image()
        => await Assert.That(Expanded(new MapIntent { ControlPoints = [Point("East Barrow", 40), Point("West Barrow", 90)] }).ControlPoints!.Select(point => point.Name).Distinct().Count())
            .IsEqualTo(4);

    [Test]
    [Arguments("Front Monument", "Front Monument")]
    [Arguments("Obelisk", "Obelisk")]
    [Arguments("East Monument", "West Monument")]
    [Arguments("Red Monument", "Blue Monument")]
    public async Task The_image_of_a_monument_keeps_its_plain_name(string stated, string image)
        => await Assert.That(Expanded(new MapIntent
        {
            Destroyables = [new DestroyableIntent { Owner = "red-team", Name = stated, Anchor = new Pt(30, 12, 30) }],
        }).Destroyables!.Select(goal => goal.Name)).IsEquivalentTo(new[] { stated, image });

    [Test]
    public async Task Two_monuments_named_for_two_sides_leave_each_team_both_names()
    {
        var played = Expanded(new MapIntent
        {
            Destroyables = [new DestroyableIntent { Owner = "red-team", Name = "East Monument", Anchor = new Pt(30, 12, 30) },
                            new DestroyableIntent { Owner = "red-team", Name = "West Monument", Anchor = new Pt(-30, 12, 30) }],
            Cores = [new CoreIntent { Owner = "red-team", Name = "East Core", Anchor = new Pt(40, 12, 40) },
                     new CoreIntent { Owner = "red-team", Name = "West Core", Anchor = new Pt(-40, 12, 40) }],
        });

        await Assert.That(played.Destroyables!.Where(goal => goal.Owner == "blue-team").Select(goal => goal.Name))
            .IsEquivalentTo(new[] { "West Monument", "East Monument" });
        await Assert.That(played.Cores!.Where(core => core.Owner == "blue-team").Select(core => core.Name))
            .IsEquivalentTo(new[] { "West Core", "East Core" });
    }

    [Test]
    public async Task A_map_listing_one_team_twice_is_expanded_without_a_copy()
        => await Assert.That(Expanded(new MapIntent
        {
            Destroyables = [new DestroyableIntent { Owner = "red-team", Anchor = new Pt(30, 12, 30) }],
        }, teams: [Team("red"), Team("red")]).Destroyables!.Count).IsEqualTo(1);

    [Test]
    public async Task Every_piece_of_the_played_intent_has_an_id_and_a_name_of_its_own()
    {
        var played = new MapIntent
        {
            Teams = Two, Symmetry = new Fold(FoldMode.Rot180),
            Wools = [Wool("red", 20), Wool("lime", -20)],
            Structures = new StructureIntent { Walls = [new WallStructure([[10, 30], [16, 30]], 12)], Chests = [new ChestMarker(11, 33, EdgeWords.North)] },
        }.Played();

        List<(string Id, PieceId Stamp)> pieces =
        [
            .. played.Wools!.Select(wool => (wool.Id, wool.Stamp)), .. played.Structures!.Walls.Select(wall => (wall.Id, wall.Stamp)),
            .. played.Structures.Chests.Select(chest => (chest.Id, chest.Stamp)),
        ];
        await Assert.That(pieces.Count).IsEqualTo(8);
        await Assert.That(pieces.Select(piece => piece.Id).Where(id => id.Length > 0).Distinct().Count()).IsEqualTo(8);
        await Assert.That(pieces.Select(piece => piece.Stamp).Distinct().Count()).IsEqualTo(8);
    }
}
