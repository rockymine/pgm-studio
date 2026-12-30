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

/// <summary>What the blocks of a stated recipe hold.</summary>
public sealed class BlockContentsTests
{
    private const string Picture = "925c3eb1503bffe5f7437d71e0019a8d78ecdd8eb70227de6936f298ff340cec";

    private static readonly PieceId Stall = new(PieceKinds.Object, "stall", 0);

    private static string Recipe(string color = "red") => $$"""
        {"kind":"blocks","parts":[{"name":"body",
          "blocks":[[1,0,0,63,0],[2,0,0,144,1],[3,0,0,176,0],[4,0,0,54,2]],
          "contents":[
            {"at":[1,0,0],"lines":[{"text":"Stall","color":"{{color}}"}]},
            {"at":[2,0,0],"head":"{{Picture}}","turn":90},
            {"at":[3,0,0],"color":"{{color}}","patterns":[{"pattern":"bl","color":"white"}]},
            {"at":[4,0,0],"items":[{"item":"arrow","count":16}]}]}]}
        """;

    private static DressingDoc Doc(string recipe) => DressingJson.Deserialize(
        $$$"""{"pieces":[{"kind":"object","id":"stall","x":0,"z":0,"recipe":"r"}],"recipes":{"r":{{{recipe}}}}}""");

    private static VoxelWorld Placed(Turn turn)
    {
        var (world, record) = (new VoxelWorld(), new WorldProvenance());
        var piece = (ObjectPiece)Doc(Recipe()).Pieces[0];
        Placer.Place(world, record, StatedRecipe.Build(piece.Blocks!),
            new Piece(Stall, new Placement(new Frame((0, 0), turn), new Height.Absolute(20))));
        return world;
    }

    private static NbtCompound Held(VoxelWorld world, string id) => Contents.Tiles(world).Single(tile => tile.Get<NbtString>("id")!.Value == id);

    private static int Rotation(VoxelWorld world) => Held(world, "Skull").Get<NbtByte>("Rot")!.Value;

    private static string Pattern(VoxelWorld world) =>
        ((NbtCompound)Held(world, "Banner").Get<NbtList>("Patterns")![0]).Get<NbtString>("Pattern")!.Value;

    [Test]
    public async Task Every_block_holds_what_its_entry_states_at_its_own_place()
    {
        var world = Placed(Turn.None);

        await Assert.That(Contents.Tiles(world).Count).IsEqualTo(4);
        foreach (var tile in Contents.Tiles(world))
        {
            var at = BlockTiles.PlaceOf(tile);
            await Assert.That(BlockTiles.Holds(world.GetBlock(at.X, at.Y, at.Z).Id)).IsTrue();
        }
        await Assert.That(Held(world, "Sign").Get<NbtString>("Text1")!.Value).IsEqualTo("""{"text":"Stall","color":"red"}""");
        await Assert.That(Rotation(world)).IsEqualTo(4);
        await Assert.That(Held(world, "Chest").Get<NbtList>("Items")!.Count).IsEqualTo(1);
    }

    [Test]
    [Arguments(Turn.Clockwise, 8, "bl")]
    [Arguments(Turn.HalfTurn, 12, "bl")]
    [Arguments(Turn.FlipX, 12, "br")]
    public async Task A_turned_or_mirrored_copy_turns_its_head_and_mirrors_its_banner(Turn turn, int rotation, string pattern)
    {
        var world = Placed(turn);

        await Assert.That(Rotation(world)).IsEqualTo(rotation);
        await Assert.That(Pattern(world)).IsEqualTo(pattern);
        await Assert.That(Contents.Tiles(world).Count).IsEqualTo(4);
    }

    [Test]
    [Arguments(Blocks.Stone)]
    [Arguments(Blocks.Chest)]
    public async Task A_block_something_else_takes_loses_what_it_held(int with)
    {
        var (world, record) = (new VoxelWorld(), new WorldProvenance());
        var piece = (ObjectPiece)Doc(Recipe()).Pieces[0];
        Placer.Place(world, record, StatedRecipe.Build(piece.Blocks!), new Piece(Stall, new Placement(default, new Height.Absolute(20))));

        Commit.Write(world, record, BuildOperations.Place, new PieceId(PieceKinds.Object, "over", 0), [(null, [new LaidBlock(4, 20, 0, with, 0)])]);

        await Assert.That(Contents.Tiles(world).Select(tile => tile.Get<NbtString>("id")!.Value)).DoesNotContain("Chest");
        await Assert.That(Contents.Tiles(world).Count).IsEqualTo(3);
    }

    private const string Plate = """
        {"layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
          {"id":"a","type":"rectangle","operation":"add","min_x":-20,"min_z":-20,"max_x":20,"max_z":20,"height":10}],"groups":[]}}],
         "dressing":{"pieces":[{"kind":"object","id":"stall","x":0,"z":0,"recipe":"r"}],"recipes":{"r":RECIPE}}}
        """;

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Team_takes_the_colour_of_the_land_and_none_where_no_team_has_it(bool teams)
    {
        var intent = teams
            ? new MapIntent
            {
                Teams = [new TeamDef { Id = "red", Color = "red" }],
                Spawns = [new SpawnIntent { Team = "red", X = -15, Z = -15, Height = new Height.Absolute(11) }],
            }
            : new MapIntent();

        var built = WorldBuilder.Build(Plate.Replace("RECIPE", Recipe("team")), intent);

        await Assert.That(Held(built.World, "Banner").Get<NbtInt>("Base")!.Value).IsEqualTo(WoolColors.DyeDamageOf(teams ? "red" : "white"));
        await Assert.That(Held(built.World, "Sign").Get<NbtString>("Text1")!.Value)
            .IsEqualTo(teams ? """{"text":"Stall","color":"red"}""" : """{"text":"Stall"}""");
        await Assert.That(built.TeamColoured.Count).IsEqualTo(2);
    }

    [Test]
    [Arguments("""[[0,0,0,63,0]]""", """{"at":[0,0,0],"items":[]}""", "parts[0].contents[0].items")]
    [Arguments("""[[0,0,0,5,0]]""", """{"at":[0,0,0],"lines":[]}""", "parts[0].contents[0].lines")]
    [Arguments("""[[0,0,0,63,0]]""", """{"at":[0,1,0],"lines":[]}""", "parts[0].contents[0].at")]
    [Arguments("""[[0,0,0,63,0]]""", """{"at":[0,0,0],"lines":[{"text":"a"},{"text":"b"},{"text":"c"},{"text":"d"},{"text":"e"}]}""", "parts[0].contents[0].lines")]
    [Arguments("""[[0,0,0,63,0]]""", """{"at":[0,0,0],"lines":[{"text":"a","color":"pink"}]}""", "parts[0].contents[0].lines[0].color")]
    [Arguments("""[[0,0,0,144,3]]""", """{"at":[0,0,0],"head":"925c3eb1503bffe5f7437d71e0019a8d","turn":90}""", "parts[0].contents[0].turn")]
    [Arguments("""[[0,0,0,144,1]]""", """{"at":[0,0,0],"head":"Notch"}""", "parts[0].contents[0].head")]
    [Arguments("""[[0,0,0,144,1]]""", """{"at":[0,0,0],"head":"925c3eb1503bffe5f7437d71e0019a8d","turn":30}""", "parts[0].contents[0].turn")]
    [Arguments("""[[0,0,0,176,0]]""", """{"at":[0,0,0],"patterns":[{"pattern":"xx","color":"red"}]}""", "parts[0].contents[0].patterns[0].pattern")]
    public async Task Contents_that_do_not_fit_their_block_are_refused_by_field(string blocks, string entry, string field)
    {
        var recipe = $$"""{"kind":"blocks","parts":[{"name":"body","blocks":{{blocks}},"contents":[{{entry}}]}]}""";

        var refused = Assert.Throws<DressingParseException>(() => Doc(recipe));

        await Assert.That(refused!.Field).IsEqualTo(field);
    }

    [Test]
    public async Task A_line_wider_than_a_sign_is_a_complaint()
    {
        var recipe = """
            {"kind":"blocks","parts":[{"name":"body","blocks":[[0,0,0,63,0]],"contents":[{"at":[0,0,0],
              "lines":[{"text":"Redsand Caravanserai","bold":true},{"text":"Stall"}]}]}]}
            """;

        var complaints = ContentsFields.Complaints(Plate.Replace("RECIPE", recipe));

        await Assert.That(complaints.Count).IsEqualTo(1);
        await Assert.That(complaints[0].Rule).IsEqualTo(DressingRules.SignLineWide);
        await Assert.That(complaints[0].Message).Contains("134 pixels");
    }
}
