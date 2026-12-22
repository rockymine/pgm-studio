using System.Text.Json;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Export.Tests;

/// <summary>Every block a build lays belongs to exactly one named thing, and no claim owns air.</summary>
public sealed class BuildRecordTests
{
    private const string Layout =
        """
        {"setup":{"mirror_mode":"rot_180","center":{"cx":0,"cz":0}},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
          {"id":"field","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":4},
          {"id":"hill","type":"rectangle","operation":"add","min_x":-30,"min_z":20,"max_x":-20,"max_z":30,"height":9}],"groups":[]} }]}
        """;

    private const string Dug =
        """
        {"setup":{"mirror_mode":"rot_180","center":{"cx":0,"cz":0}},"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
          {"id":"field","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":10}],"groups":[]} }],
         "modifiers": [
           { "id": "pit", "op": "level", "top": 5, "inner": 1, "outer": 1,
             "mask": { "areas": [ { "kind": "polygon", "points": [[-10, -10], [10, -10], [10, 10], [-10, 10]] } ], "mirror": false } } ]}
        """;

    private static MapIntent Intent() => new()
    {
        Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
        Spawns =
        [
            new SpawnIntent { Team = "red", Point = new Pt(-20, 4, 0), Yaw = 0 },
            new SpawnIntent { Team = "blue", Point = new Pt(20, 4, 0), Yaw = 180 },
        ],
        Wools =
        [
            new WoolIntent { Owner = "red", Color = "red", Spawn = new Pt(-10, 4, 10), Monuments = [new MonumentIntent { Team = "blue" }] },
            new WoolIntent { Owner = "blue", Color = "blue", Spawn = new Pt(10, 4, 10), Monuments = [new MonumentIntent { Team = "red" }] },
        ],
        Observer = new ObserverIntent { Point = new Pt(0, 30, 0), Yaw = 0 },
        Meta = new MetaIntent { Name = "Test", Authors = [new AuthorIntent { Name = "alice" }] },
    };

    private static readonly string[] Standing = [PieceKinds.IronCube, PieceKinds.Chest, PieceKinds.FlagPost, PieceKinds.RedstoneLine];

    private static IEnumerable<string> Boards()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(dir!.FullName, "tests", "fixtures", "boards"))) dir = dir.Parent;
        return Directory.GetFiles(Path.Combine(dir.FullName, "tests", "fixtures", "boards"), "*.layout.json").Order();
    }

    // Every fixture board and a board with a flag, built once.
    private static readonly Lazy<List<(string Name, WorldProvenance Record)>> Built = new(() =>
    {
        var web = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var flag = new FlagIntent { Name = "Flag", Color = "yellow", Posts = [new FlagPostIntent { Name = "Hill", At = new Pt(-20.5, 0, 25.5) }] };
        var boards = Boards().Select(layout => (Name: Path.GetFileName(layout), Layout: File.ReadAllText(layout),
                Intent: JsonSerializer.Deserialize<MapIntent>(File.ReadAllText(layout.Replace(".layout.json", ".intent.json")), web)!))
            .Append((Name: "flag", Layout, Intent: Intent() with { Flags = [flag] }));
        return [.. boards.Select(board => (board.Name, WorldBuilder.Build(board.Layout, board.Intent).Provenance))];
    });

    [Test]
    public async Task Every_thing_a_fixture_board_places_is_listed_and_every_listed_piece_owns_blocks()
    {
        foreach (var (name, record) in Built.Value)
        {
            var owners = record.Every.Select(entry => entry.Claim.Owner!.Value).ToHashSet();
            var listed = record.Pieces.Select(piece => piece.Id).ToHashSet();

            await Assert.That(owners.Where(ColumnClaim.BuiltBy).Except(listed)).IsEmpty().Because(name);
            await Assert.That(listed.Except(owners)).IsEmpty().Because(name);
            await Assert.That(record.Pieces.Select(piece => piece.Parent).OfType<PieceId>().Except(listed)).IsEmpty().Because(name);
        }
    }

    [Test]
    public async Task A_monument_and_a_marker_name_the_piece_they_belong_to()
    {
        var parents = Built.Value.SelectMany(board => board.Record.Pieces).Where(piece => piece.Parent is not null)
            .Select(piece => (piece.Id.Kind, Parent: piece.Parent!.Value.Kind)).ToHashSet();

        await Assert.That(parents).Contains((PieceKinds.WoolMonument, PieceKinds.Spawn));
        await Assert.That(parents).Contains((PieceKinds.Marker, PieceKinds.WoolRoom));
    }

    [Test]
    public async Task Every_thing_placed_on_the_ground_of_a_fixture_board_measures_no_height_difference()
    {
        var standing = new Dictionary<PieceId, int>();
        foreach (var (name, record) in Built.Value)
            foreach (var (thing, height) in HeightDifference.OfThings(record)
                         .Where(entry => Standing.Contains(entry.Key.Kind)))
                standing[thing with { Unit = $"{name}:{thing.Unit}" }] = height;

        await Assert.That(standing.Keys.Select(thing => thing.Kind).Distinct()).IsEquivalentTo(Standing);
        await Assert.That(standing.Where(entry => entry.Value != 0)).IsEmpty();
    }

    [Test]
    public async Task Every_block_has_one_named_owner_and_no_air_is_owned()
    {
        var built = WorldBuilder.Build(Layout, Intent());
        var record = built.Provenance;
        var unowned = new List<(int X, int Y, int Z)>();
        var shared = new List<(int X, int Y, int Z)>();
        foreach (var (x, z, runs) in WorldColumns.Of(built.World))
            foreach (var run in runs)
                for (var y = run.YBottom; y <= run.YTopCourse; y++)
                {
                    var owners = record.StackAt(x, z).Count(claim => claim.Courses is { } courses && courses.Contains(y));
                    if (owners == 0) unowned.Add((x, y, z));
                    else if (owners > 1) shared.Add((x, y, z));
                }
        var ownedAir = record.Every
            .SelectMany(entry => entry.Claim.Courses?.Courses().Select(y => (entry.Cell.X, Y: y, entry.Cell.Z)) ?? [])
            .Where(block => built.World.GetBlock(block.X, block.Y, block.Z).Id == 0).ToList();

        await Assert.That(unowned).IsEmpty();
        await Assert.That(shared).IsEmpty();
        await Assert.That(ownedAir).IsEmpty();
        await Assert.That(record.Every.Where(entry => entry.Claim.Owner is null)).IsEmpty();
    }

    [Test]
    public async Task A_ground_block_is_owned_by_the_shape_that_laid_it()
    {
        var built = WorldBuilder.Build(Layout, Intent());

        await Assert.That(built.Provenance.ClaimAt(35, 2, -35)?.Owner).IsEqualTo(new PieceId(StageNames.Shape, "field", 0));
        await Assert.That(built.Provenance.ClaimAt(-25, 7, 25)?.Owner).IsEqualTo(new PieceId(StageNames.Shape, "hill", 0));
        await Assert.That(built.Provenance.ClaimAt(25, 7, -25)?.Owner).IsEqualTo(new PieceId(StageNames.Shape, "hill", 1));
    }

    [Test]
    [Arguments(Layout)]
    [Arguments(Dug)]
    public async Task Every_block_was_laid_by_the_step_whose_claim_owns_it(string layout)
    {
        var built = WorldBuilder.Build(layout, Intent());
        var record = built.Provenance;
        var disagree = new List<(int X, int Y, int Z)>();
        foreach (var (x, z, runs) in WorldColumns.Of(built.World))
            foreach (var run in runs)
                for (var y = run.YBottom; y <= run.YTopCourse; y++)
                {
                    var owner = record.ClaimAt(x, y, z)?.Owner;
                    var laid = record.LaidAt(x, y, z, pastPaint: true);
                    var agrees = laid is not null && laid.Stacks.TryGetValue((x, z), out var claims)
                        && claims.Any(claim => claim.Owner == owner && claim.Courses is { } courses && courses.Contains(y));
                    if (!agrees) disagree.Add((x, y, z));
                }

        await Assert.That(disagree).IsEmpty();
    }

    [Test]
    public async Task A_dug_block_is_a_removed_block_of_the_step_that_dug_it()
    {
        var built = WorldBuilder.Build(Dug, Intent());
        var pit = built.Provenance.Steps.Single(step => step.Stage == "modifier pit");

        await Assert.That(pit.Removed[(0, 0)].Contains(7)).IsTrue();
        await Assert.That(built.World.GetBlock(0, 7, 0).Id).IsEqualTo(0);
        await Assert.That(built.Provenance.LaidAt(0, 7, 0)).IsNull();
        await Assert.That(built.Provenance.ClaimAt(0, 7, 0)).IsNull();
    }
}
