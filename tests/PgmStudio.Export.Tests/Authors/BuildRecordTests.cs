using PgmStudio.Geom;
using PgmStudio.Build.Builder;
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
        {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
          {"id":"field","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":4},
          {"id":"hill","type":"rectangle","operation":"add","min_x":-30,"min_z":20,"max_x":-20,"max_z":30,"height":9}],"groups":[]} }]}
        """;

    private const string Dug =
        """
        {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
          {"id":"field","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":10}],"groups":[]} }],
         "modifiers": [
           { "id": "pit", "op": "level", "top": 5, "inner": 1, "outer": 1,
             "mask": { "areas": [ { "type": "polygon", "vertices": [[-10, -10], [10, -10], [10, 10], [-10, 10]] } ], "mirror": false } } ]}
        """;

    private static MapIntent Intent() => new()
    {
        Symmetry = new Fold(FoldMode.Rot180),
        Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
        Spawns =
        [
            new SpawnIntent { Team = "red", X = -20, Z = 0, Height = new Height.Absolute(4), Turn = 0 },
            new SpawnIntent { Team = "blue", X = 20, Z = 0, Height = new Height.Absolute(4), Turn = 180 },
        ],
        Wools =
        [
            new WoolIntent { Owner = "red", Color = "red", Spawn = WoolSpawnIntent.At(new Pt(-10, 4, 10)), Monuments = [new MonumentIntent { Team = "blue" }] },
            new WoolIntent { Owner = "blue", Color = "blue", Spawn = WoolSpawnIntent.At(new Pt(10, 4, 10)), Monuments = [new MonumentIntent { Team = "red" }] },
        ],
        Observer = new ObserverIntent { X = 0, Z = 0, Height = new Height.Absolute(30), Turn = 0 },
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
    private static readonly Lazy<List<(string Name, VoxelWorld World, WorldProvenance Record)>> Built = new(() =>
    {
        var web = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var flag = new FlagIntent { Name = "Flag", Color = "yellow", Posts = [new FlagPostIntent { Name = "Hill", X = -20.5, Z = 25.5 }] };
        var boards = Boards().Select(layout => (Name: Path.GetFileName(layout), Layout: File.ReadAllText(layout),
                Intent: JsonSerializer.Deserialize<MapIntent>(File.ReadAllText(layout.Replace(".layout.json", ".intent.json")), web)!))
            .Append((Name: "flag", Layout, Intent: Intent() with { Flags = [flag] }));
        return [.. boards.Select(board => (board.Name, Built: WorldBuilder.Build(board.Layout, board.Intent))).Select(board => (board.Name, board.Built.World, board.Built.Provenance))];
    });

    [Test]
    public async Task Every_piece_a_fixture_board_places_is_listed_and_every_listed_piece_owns_blocks()
    {
        foreach (var (name, _, record) in Built.Value)
        {
            var owners = record.Every.Select(entry => entry.Held.Piece).ToHashSet();
            var listed = record.Pieces.Select(piece => piece.Id).ToHashSet();

            await Assert.That(owners.Where(owner => owner.Built).Except(listed)).IsEmpty().Because(name);
            await Assert.That(listed.Where(piece => record.WholeOf(piece).Count == 0)).IsEmpty().Because(name);
            await Assert.That(record.Pieces.Select(piece => piece.Parent).OfType<PieceId>().Except(listed)).IsEmpty().Because(name);
        }
    }

    [Test]
    public async Task A_monument_and_a_marker_name_the_piece_they_belong_to()
    {
        var parents = Built.Value.SelectMany(board => board.Record.Pieces.Where(piece => piece.Parent is not null)
            .Select(piece => (piece.Id.Kind, Parent: board.Record.Listed(piece.Parent!.Value)!.Use))).ToHashSet();

        await Assert.That(parents).Contains((PieceKinds.WoolMonument, PieceKinds.Spawn));
        await Assert.That(parents).Contains((PieceKinds.Marker, PieceKinds.WoolRoom));
    }

    [Test]
    public async Task Every_piece_placed_on_the_ground_of_a_fixture_board_measures_no_height_difference()
    {
        var standing = new Dictionary<PieceId, int>();
        foreach (var (name, _, record) in Built.Value)
            foreach (var (piece, height) in HeightDifference.OfPieces(record)
                         .Where(entry => Standing.Contains(entry.Key.Kind)))
                standing[piece with { Unit = $"{name}:{piece.Unit}" }] = height;

        await Assert.That(standing.Keys.Select(piece => piece.Kind).Distinct()).IsEquivalentTo(Standing);
        await Assert.That(standing.Where(entry => entry.Value != 0)).IsEmpty();
    }

    [Test]
    public async Task Every_block_has_one_named_owner_and_no_air_is_owned()
    {
        var built = WorldBuilder.Build(Layout, Intent());
        var record = built.Provenance;
        var unowned = new List<BlockPlace>();
        var shared = new List<BlockPlace>();
        foreach (var (x, z, runs) in WorldColumns.Of(built.World))
            foreach (var run in runs)
                for (var y = run.YBottom; y <= run.YTopCourse; y++)
                {
                    var owners = record.StackAt(x, z).Count(held => held.Courses.Contains(y));
                    if (owners == 0) unowned.Add((x, y, z));
                    else if (owners > 1) shared.Add((x, y, z));
                }
        var ownedAir = record.Every
            .SelectMany(entry => entry.Held.Courses.Courses().Select(y => (entry.Cell.X, Y: y, entry.Cell.Z)))
            .Where(block => built.World.GetBlock(block.X, block.Y, block.Z).Id == 0).ToList();

        await Assert.That(unowned).IsEmpty();
        await Assert.That(shared).IsEmpty();
        await Assert.That(ownedAir).IsEmpty();
    }

    [Test]
    public async Task Every_solid_block_of_a_fixture_board_is_owned()
    {
        foreach (var (name, world, record) in Built.Value)
        {
            var unowned = WorldColumns.Of(world).SelectMany(column => column.Runs
                .SelectMany(run => Enumerable.Range(run.YBottom, run.YTopCourse - run.YBottom + 1))
                .Where(y => record.BlockAt(column.X, y, column.Z) is null).Select(y => (column.X, y, column.Z)));
            await Assert.That(unowned).IsEmpty().Because(name);
        }
    }

    [Test]
    public async Task Every_step_that_places_a_piece_names_a_listed_one()
    {
        foreach (var (name, _, record) in Built.Value)
        {
            var listed = record.Pieces.Select(piece => piece.Id).ToHashSet();
            await Assert.That(record.Steps.Where(step => step.Operation == BuildOperations.Place && !listed.Contains(step.Piece)).Select(step => step.Name))
                .IsEmpty().Because(name);
        }
    }

    [Test]
    public async Task Every_step_states_a_stage_and_an_operation_of_the_build_and_paint_only_colours()
    {
        var steps = Built.Value.SelectMany(board => board.Record.Steps).ToList();

        await Assert.That(steps.Select(step => step.Stage).Except(BuildStages.All)).IsEmpty();
        await Assert.That(steps.Select(step => step.Operation).Except(BuildOperations.All)).IsEmpty();
        await Assert.That(steps.Where(step => step.Operation == BuildOperations.Paint && step.Laid.Count + step.Removed.Count > 0)).IsEmpty();
        await Assert.That(steps.Any(step => step.Coloured.Count > 0)).IsTrue();
    }

    [Test]
    public async Task An_iron_cube_in_a_spawn_house_stands_on_the_ground_as_it_was_laid()
    {
        var cube = new IronCube(-24, 0, false, new PieceId(PieceKinds.IronCube, "added", 0));
        var bare = WorldBuilder.Build(Layout, Intent() with { Spawns = [], IronCubes = [cube] });
        var housed = WorldBuilder.Build(Layout, Intent() with { IronCubes = [cube] });

        await Assert.That(housed.Provenance.StackAt(-24, 0).Any(held => housed.Provenance.Is(held.Piece, PieceKinds.Spawn))).IsTrue();
        await Assert.That(housed.Provenance.BoxOf(cube.Stamp)).IsEqualTo(bare.Provenance.BoxOf(cube.Stamp));
    }

    [Test]
    public async Task A_piece_reaching_out_of_the_world_is_reported_and_not_built()
    {
        var cube = new IronCube(-26, 24, false, new PieceId(PieceKinds.IronCube, "high", 0));
        var built = WorldBuilder.Build(Layout.Replace("\"height\":9", "\"height\":255"), Intent() with { IronCubes = [cube] });

        var said = MapCriteria.OfGoals(built).Single(finding => finding.Rule == ExportRules.OutsideTheWorld);
        await Assert.That((said.Severity, said.SubjectIds[0])).IsEqualTo((Severity.Complaint, $"{cube.Stamp}"));
        await Assert.That(built.Provenance.BlocksOf(cube.Stamp)).IsEmpty();
        await Assert.That(built.World.GetBlock(-26, 255, 24).Id).IsEqualTo(0);
    }

    [Test]
    public async Task Every_id_a_map_names_finds_the_steps_of_its_own_side()
    {
        var stored = Intent() with
        {
            Spawns = [new SpawnIntent { Id = "spawn-red", Team = "red", X = -20, Z = 0, Height = new Height.Absolute(4), Turn = 0 }],
            Wools = [new WoolIntent { Id = "wool-red", Owner = "red", Color = "red", Spawn = WoolSpawnIntent.At(new Pt(-10, 4, 10)), Monuments = [new MonumentIntent { Team = "blue" }] }],
            Destroyables = [new DestroyableIntent { Recipe = "pillar-3", Id = "monument-red", Owner = "red", Anchor = new Pt(-20, 4, -20) }],
            Flags = [new FlagIntent { Team = "red", Posts = [new FlagPostIntent { X = -30.5, Z = 0.5 }] }],
        };
        var played = stored.Played();
        var record = WorldBuilder.Build(Layout, stored).Provenance;
        var ids = played.Spawns.Select(spawn => spawn.Id).Concat(played.Wools!.Select(wool => wool.Id))
            .Concat(played.Destroyables!.Select(goal => goal.Id)).Concat(IntentNaming.Flags(played).Select(flag => flag.Id)).ToList();

        await Assert.That(ids.Count).IsEqualTo(8);
        foreach (var id in ids)
        {
            var names = PieceNames.Called(stored, [PieceWord.Of(id)]);
            var found = record.Steps.Select(step => step.Piece).Where(piece => names.Any(PieceWord.Of(piece.ToString()).Meets)).ToList();
            await Assert.That(found).IsNotEmpty().Because(id);
            await Assert.That(found.Select(piece => piece.Image).Distinct().Count()).IsEqualTo(1).Because(id + ": " + string.Join(" ", found.Distinct()));
        }
    }

    [Test]
    public async Task A_ground_block_is_owned_by_the_shape_that_laid_it()
    {
        var built = WorldBuilder.Build(Layout, Intent());

        await Assert.That(built.Provenance.BlockAt(35, 2, -35)?.Piece).IsEqualTo(new PieceId(PieceKinds.Shape, "field", 0));
        await Assert.That(built.Provenance.BlockAt(-25, 7, 25)?.Piece).IsEqualTo(new PieceId(PieceKinds.Shape, "hill", 0));
        await Assert.That(built.Provenance.BlockAt(25, 7, -25)?.Piece).IsEqualTo(new PieceId(PieceKinds.Shape, "hill", 1));
    }

    [Test]
    [Arguments(Layout)]
    [Arguments(Dug)]
    public async Task Every_block_was_laid_by_a_step_of_the_piece_that_owns_it(string layout)
    {
        var built = WorldBuilder.Build(layout, Intent());
        var record = built.Provenance;
        var disagree = new List<BlockPlace>();
        foreach (var (x, z, runs) in WorldColumns.Of(built.World))
            foreach (var run in runs)
                for (var y = run.YBottom; y <= run.YTopCourse; y++)
                {
                    var agrees = record.BlockAt(x, y, z) is { } block && block.Laid.Piece == block.Piece
                        && block.Laid.Laid.Any(part => part.Name == block.Part && part.Columns.GetValueOrDefault((x, z)).Contains(y));
                    if (!agrees) disagree.Add((x, y, z));
                }

        await Assert.That(disagree).IsEmpty();
    }

    [Test]
    public async Task A_dug_block_is_a_removed_block_of_the_step_that_dug_it()
    {
        var built = WorldBuilder.Build(Dug, Intent());
        var pit = built.Provenance.Steps.Single(step => step.Piece == new PieceId(PieceKinds.Modifier, "pit", 0));

        await Assert.That(pit.Removed.Single().Columns[(0, 0)].Contains(7)).IsTrue();
        await Assert.That(built.World.GetBlock(0, 7, 0).Id).IsEqualTo(0);
        await Assert.That(built.Provenance.BlockAt(0, 7, 0)).IsNull();
    }

    private static string OnField(string shapes, string layer) => $$$"""
        {"pieces":[{"id":"kiln","kind":"object"}],"layers":[
          {"id":"ground","base_y":0,"layout":{"shapes":[
            {"id":"field","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":9}{{{shapes}}}],
           "groups":[{"id":"land","mirrors":false,"shapeIds":["field"]}]}},
          {"id":"kiln-base",{{{layer}}},"layout":{"shapes":[
            {"id":"base","type":"rectangle","operation":"add","min_x":0,"min_z":0,"max_x":4,"max_z":4,"floor":4,"height":8}],
           "groups":[{"id":"kiln","mirrors":false,"shapeIds":["base"]}]}}]}
        """;

    [Test]
    public async Task A_shape_that_lowers_its_layer_leaves_the_courses_another_layer_holds()
    {
        const string Dock = """,{"id":"dock","type":"rectangle","operation":"add","min_x":-6,"min_z":-6,"max_x":10,"max_z":10,"height_mode":"level","height":3}""";
        var record = WorldBuilder.Build(OnField(Dock, "\"base_y\":0,\"piece\":\"kiln\""), new MapIntent()).Provenance;

        await Assert.That(record.BlockAt(-4, 5, -4)).IsNull();
        for (var y = 4; y < 12; y++)
            await Assert.That(record.BlockAt(2, y, 2)?.Piece).IsEqualTo(new PieceId(PieceKinds.Object, "kiln", 0));
    }

    [Test]
    [Arguments("\"base_y\":0,\"seat\":\"ground\",\"piece\":\"kiln\"", PieceKinds.Object, "kiln")]
    [Arguments("\"base_y\":20,\"seat\":\"ground\"", PieceKinds.Shape, "base")]
    public async Task Ground_cut_for_a_seated_layer_is_cut_by_what_is_seated(string layer, string kind, string unit)
    {
        const string Rise = """,{"id":"rise","type":"rectangle","operation":"add","min_x":2,"min_z":0,"max_x":10,"max_z":4,"height":20}""";
        var record = WorldBuilder.Build(OnField(Rise, layer), new MapIntent()).Provenance;

        var cut = record.Steps.Where(step => step.Stage == BuildStages.Ground && step.Removed.Any(part => part.Columns.GetValueOrDefault((2, 2)).Contains(18))).ToList();
        await Assert.That(cut.Select(step => step.Piece)).IsEquivalentTo([new PieceId(kind, unit, 0)]);
        await Assert.That(record.Steps.Select(step => step.Piece.Kind)).DoesNotContain(PieceKinds.Ground);
    }
}
