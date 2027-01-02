using fNbt;
using PgmStudio.Build.Builder;
using PgmStudio.Build.Place;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Recipes.Stated;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>The armour stands a stated recipe stands.</summary>
public sealed class ArmourStandTests
{
    private const string Picture = "925c3eb1503bffe5f7437d71e0019a8d78ecdd8eb70227de6936f298ff340cec";

    private const string Figure = $$$"""
        {"at":[2.5,0,0.5],"turn":90,"small":true,"pose":{"rightArm":[-90,0,90]},"name":{"text":"Maker","color":"team"},
         "hand":{"item":"brown_mushroom_block"},"head":{"item":"skull","head":"{{{Picture}}}"},
         "legs":{"item":"leather_leggings","color":"team"},"feet":{"item":"leather_boots","color":"#a05522"}}
        """;

    private static string Recipe(string stand = Figure, string blocks = "[[0,0,0,1,0]]") =>
        $$"""{"kind":"blocks","parts":[{"name":"body","blocks":{{blocks}},"stands":[{{stand}}]}]}""";

    private static DressingDoc Doc(string recipe) => DressingJson.Deserialize(
        $$$"""{"pieces":[{"kind":"object","id":"stall","x":0,"z":0,"recipe":"r"}],"recipes":{"r":{{{recipe}}}}}""");

    private static VoxelWorld Placed(Turn turn, string? recipe = null)
    {
        var (world, record) = (new VoxelWorld(), new WorldProvenance());
        var piece = (ObjectPiece)Doc(recipe ?? Recipe()).Pieces[0];
        Placer.Place(world, record, StatedRecipe.Build(piece.Blocks!),
            new Piece(new PieceId(PieceKinds.Object, "stall", 0), new Placement(new Frame((0, 0), turn), new Height.Absolute(20))));
        return world;
    }

    private static double[] Place(NbtCompound figure) => [.. figure.Get<NbtList>("Pos")!.Cast<NbtDouble>().Select(value => value.Value)];

    private static float Yaw(NbtCompound figure) => figure.Get<NbtList>("Rotation")!.Get<NbtFloat>(0).Value;

    [Test]
    [Arguments(Turn.None, 2.5, 0.5, 90f)]
    [Arguments(Turn.Clockwise, 0.5, 2.5, 180f)]
    [Arguments(Turn.HalfTurn, -1.5, 0.5, 270f)]
    public async Task A_turned_piece_turns_where_its_figure_stands_and_looks(Turn turn, double x, double z, float yaw)
    {
        var figure = Contents.Figures(Placed(turn)).Single();

        await Assert.That(Place(figure)).IsEquivalentTo(new[] { x, 20, z });
        await Assert.That(Yaw(figure)).IsEqualTo(yaw);
    }

    [Test]
    public async Task The_written_world_reads_back_the_pose_the_clothes_and_the_name()
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        try
        {
            AnvilRegionWriter.Write(Placed(Turn.None), folder);
            var figure = Directory.GetFiles(folder, "*.mca").SelectMany(AnvilRegion.ReadChunks)
                .SelectMany(chunk => chunk.Level.Get<NbtList>("Entities")!.Cast<NbtCompound>()).Single();

            await Assert.That(figure.Get<NbtString>("id")!.Value).IsEqualTo("ArmorStand");
            await Assert.That(figure.Get<NbtCompound>("Pose")!.Get<NbtList>("RightArm")!.Cast<NbtFloat>().Select(angle => angle.Value))
                .IsEquivalentTo(new[] { -90f, 0f, 90f });
            var worn = figure.Get<NbtList>("Equipment")!.Cast<NbtCompound>().ToList();
            await Assert.That(worn[0].Get<NbtString>("id")!.Value).IsEqualTo("minecraft:brown_mushroom_block");
            await Assert.That(worn[1].Get<NbtCompound>("tag")!.Get<NbtCompound>("display")!.Get<NbtInt>("color")!.Value).IsEqualTo(0xa05522);
            await Assert.That(worn[3].Count).IsEqualTo(0);
            await Assert.That(worn[4].Get<NbtCompound>("tag")!.Get<NbtCompound>("SkullOwner")!.Get<NbtString>("Id")!.Value).IsNotEmpty();
            await Assert.That(figure.Get<NbtString>("CustomName")!.Value).Contains("Maker");
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    [Test]
    public async Task A_part_with_no_block_still_stands_its_figure()
    {
        var recipe = Recipe("""{"at":[0.5,1,0.5],"invisible":true,"head":{"item":"wool"},"name":{"text":"Wool"}}""", "[]");

        await Assert.That(Contents.Figures(Placed(Turn.None, recipe)).Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_yielding_piece_whose_place_is_taken_leaves_no_figure()
    {
        var (world, record) = (new VoxelWorld(), new WorldProvenance());
        var stamp = StatedRecipe.Build(((ObjectPiece)Doc(Recipe()).Pieces[0]).Blocks!);
        var at = new Placement(default, new Height.Absolute(20), Writes.Yield);
        Commit.Write(world, record, BuildOperations.Place, new PieceId(PieceKinds.Object, "first", 0), [(null, [new LaidBlock(0, 20, 0, Blocks.Stone, 0)])]);

        Placer.Place(world, record, stamp, new Piece(new PieceId(PieceKinds.Object, "stall", 0), at));

        await Assert.That(Contents.Figures(world)).IsEmpty();
        await Assert.That(record.Pieces.Any(piece => piece.Id.Unit == "stall")).IsFalse();
    }

    private const string Plate = """
        {"symmetry":{"mode":"rot_180","centerX":0,"centerZ":0},"layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
          {"id":"a","type":"rectangle","operation":"add","min_x":-20,"min_z":0,"max_x":20,"max_z":20,"height":10,"floor":0}],
          "groups":[{"id":"half","mirrors":true,"shapeIds":["a"]}]}}],
         "dressing":{"pieces":[{"kind":"object","id":"stall","x":8,"z":8,"recipe":"r"}],"recipes":{"r":RECIPE}}}
        """;

    [Test]
    public async Task A_built_map_stands_the_figure_of_a_recipe_with_no_block()
    {
        var built = WorldBuilder.Build(Plate.Replace("RECIPE", Recipe("""{"at":[0.5,0,0.5],"invisible":true}""", "[]")), new MapIntent());

        await Assert.That(Place(Contents.Figures(built.World).Single())[1]).IsEqualTo(10d);
    }

    private static MapIntent Teams() => new()
    {
        Symmetry = new Fold(FoldMode.Rot180),
        Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
        Spawns =
        [
            new SpawnIntent { Team = "red", X = -15, Z = 15, Height = new Height.Absolute(11) },
            new SpawnIntent { Team = "blue", X = 15, Z = -15, Height = new Height.Absolute(11) },
        ],
    };

    [Test]
    public async Task Both_halves_have_the_figure_in_the_colour_of_their_team_with_the_same_pose()
    {
        var built = WorldBuilder.Build(Plate.Replace("RECIPE", Recipe()), Teams());
        var figures = Contents.Figures(built.World);

        await Assert.That(figures.Count).IsEqualTo(2);
        await Assert.That(figures.Select(Yaw).Order()).IsEquivalentTo(new[] { 90f, 270f });
        await Assert.That(figures.Select(figure => figure.Get<NbtCompound>("Pose")!.ToString()).Distinct().Count()).IsEqualTo(1);
        var dyes = figures.Select(figure => ((NbtCompound)figure.Get<NbtList>("Equipment")![2]).Get<NbtCompound>("tag")!
            .Get<NbtCompound>("display")!.Get<NbtInt>("color")!.Value).ToList();
        await Assert.That(dyes.Distinct().Count()).IsEqualTo(2);
        await Assert.That(figures.Any(StandEntities.SaysTeam)).IsFalse();
    }

    [Test]
    [Arguments("""[5.5,-3,0.5]""", false, true)]
    [Arguments("""[5.5,-3,0.5]""", true, false)]
    [Arguments("""[5.5,0,0.5]""", false, false)]
    public async Task A_visible_figure_inside_a_full_block_is_a_complaint(string at, bool invisible, bool complains)
    {
        var stand = $$"""{"at":{{at}},"invisible":{{(invisible ? "true" : "false")}}}""";

        var built = WorldBuilder.Build(Plate.Replace("RECIPE", Recipe(stand)), new MapIntent());

        await Assert.That(built.Declines.Any(finding => finding.Rule == DressingRules.FigureInBlock)).IsEqualTo(complains);
    }

    [Test]
    [Arguments("""{"at":[0,0]}""", "parts[0].stands[0].at")]
    [Arguments("""{"at":[0,0,0],"pose":{"tail":[0,0,0]}}""", "parts[0].stands[0].pose.tail")]
    [Arguments("""{"at":[0,0,0],"pose":{"head":[0,0]}}""", "parts[0].stands[0].pose.head")]
    [Arguments("""{"at":[0,0,0],"hand":{"item":"laser"}}""", "parts[0].stands[0].hand.item")]
    [Arguments("""{"at":[0,0,0],"legs":{"item":"leather_boots"}}""", "parts[0].stands[0].legs.item")]
    [Arguments("""{"at":[0,0,0],"chest":{"item":"iron_chestplate","color":"#ffffff"}}""", "parts[0].stands[0].chest.color")]
    [Arguments("""{"at":[0,0,0],"head":{"item":"iron_helmet","head":"925c3eb1503bffe5f7437d71e0019a8d"}}""", "parts[0].stands[0].head.head")]
    [Arguments("""{"at":[0,0,0],"hand":{"item":"arrow","count":2}}""", "parts[0].stands[0].hand.count")]
    [Arguments("""{"at":[0,0,0],"name":{"text":"a","color":"pink"}}""", "parts[0].stands[0].name.color")]
    public async Task A_figure_the_game_cannot_stand_is_refused_by_field(string stand, string field)
    {
        var refused = Assert.Throws<DressingParseException>(() => Doc(Recipe(stand)));

        await Assert.That(refused!.Field).IsEqualTo(field);
    }
}
