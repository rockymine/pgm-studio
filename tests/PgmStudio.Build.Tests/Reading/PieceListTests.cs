using fNbt;
using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Fluids;
using PgmStudio.Build.Recipes.Destroyables;
using PgmStudio.Build.Recipes.IronCubes;
using PgmStudio.Build.Recipes.Chests;
using PgmStudio.Build.Recipes.Clouds;
using PgmStudio.Build.Recipes.Boulders;
using PgmStudio.Build.Recipes.Trees;
using System.Text.Json.Serialization;
using System.Reflection;
using System.Text.Json;
using PgmStudio.Build.Builder;
using PgmStudio.Build.Brushes;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>The reader table, the operation table and the recipes against each other and against the documents.</summary>
public sealed class PieceListTests
{
    private static readonly Fold HalfTurn = new(FoldMode.Rot180, 0, 0);

    [Test]
    public async Task Every_piece_word_has_one_recipe_and_an_operation_for_each_statement_of_it()
    {
        await Assert.That(RecipeCatalogue.All.Select(recipe => recipe.Word).Order()).IsEquivalentTo(PieceKinds.All.Order());
        await Assert.That(OperationTable.Rows.Select(row => (row.Word, row.Settings)))
            .IsEquivalentTo(RecipeCatalogue.All.SelectMany(recipe => recipe.Settings.Select(settings => (recipe.Word, settings))));
    }

    [Test]
    public async Task Every_game_piece_is_built_by_its_recipe()
    {
        var played = OperationTable.Rows.Where(row => row.Stage == BuildStages.GamePieces).Select(row => row.Word).Distinct();
        await Assert.That(played.Where(word => RecipeCatalogue.Of(word).Build is null).Except(PieceKinds.OfTheGround)).IsEmpty();
    }

    [Test]
    public async Task Every_piece_that_stands_at_one_point_is_built_by_its_recipe()
    {
        var points = OperationTable.Rows.Where(row => row.Settings.IsAssignableTo(typeof(IPointPlacement))).Select(row => row.Word).ToList();
        await Assert.That(points.Count).IsEqualTo(6);
        await Assert.That(points.Where(word => RecipeCatalogue.Of(word) is not { Build: not null, Reads: not null })).IsEmpty();
    }

    [Test]
    public async Task A_seeded_recipe_builds_one_stamp_from_one_seed_and_another_from_the_next()
    {
        static List<LaidBlock> Laid(Stamp stamp) => [.. stamp.Walk(default).SelectMany(owned => owned.Part.Blocks)];
        foreach (var build in new Func<uint, Stamp>[] {
            seed => TreeRecipe.Build(new(new TreeStyle(), seed)), seed => BoulderRecipe.Build(new(new BoulderStyle(), seed)), seed => CloudRecipe.Build(new(CloudForm.Heap, 9, seed)) })
        {
            await Assert.That(Laid(build(3))).IsEquivalentTo(Laid(build(3)));
            await Assert.That(Laid(build(3)).ToHashSet().SetEquals(Laid(build(4)))).IsFalse();
        }
    }

    [Test]
    [Arguments(0.0)]
    [Arguments(0.6)]
    public async Task A_boulder_lies_with_its_foot_and_bed_under_the_ground_and_its_rock_over_it(double rise)
    {
        var parts = BoulderRecipe.Build(new(new BoulderStyle { Size = 10 }, 3, (rise, 0))).Parts.OfType<StampPart>().ToDictionary(part => part.Name, part => part.Blocks);
        var lowest = parts[StampParts.Foot].Select(block => block.Y).Distinct().ToList();
        await Assert.That(lowest.Count).IsEqualTo(1);
        await Assert.That(lowest[0]).IsLessThan(parts.Where(part => part.Key != StampParts.Foot).SelectMany(part => part.Value).Min(block => block.Y));
        await Assert.That(parts.ContainsKey(StampParts.Bed)).IsEqualTo(rise > 0);
        var rock = parts[StampParts.Rock].ToLookup(block => (block.X, block.Z), block => block.Y);
        await Assert.That(parts.GetValueOrDefault(StampParts.Bed, []).All(block => rock[(block.X, block.Z)].All(over => over > block.Y))).IsTrue();
    }

    [Test]
    public async Task A_recipe_builds_every_piece_that_states_all_it_needs()
    {
        var pieces = PieceReader.Read(Board(HalfTurn), Options(HalfTurn), Ground).Pieces
            .Where(piece => RecipeCatalogue.Of(piece.Id.Kind).Build is { } build && build.From.IsInstanceOfType(piece.Settings)).ToList();
        await Assert.That(pieces.Select(piece => piece.Id.Kind).Distinct().Count()).IsGreaterThan(8);
        foreach (var piece in pieces)
            await Assert.That(RecipeCatalogue.Build(piece).Footprint).IsNotEmpty().Because(piece.Id.ToString());
    }

    [Test]
    public async Task A_recipe_refuses_a_statement_it_does_not_build_from_and_names_the_piece()
    {
        var told = PieceReader.Read(Board(Fold.None), Options(Fold.None), Ground).Pieces
            .Where(piece => RecipeCatalogue.Of(piece.Id.Kind).Build is { } build && !build.From.IsInstanceOfType(piece.Settings)).ToList();
        await Assert.That(told.Select(piece => piece.Id.Kind)).Contains(PieceKinds.Wall);
        foreach (var piece in told)
            await Assert.That(() => RecipeCatalogue.Build(piece)).Throws<ArgumentException>().WithMessageContaining(piece.Id.ToString());
    }

    [Test]
    public async Task A_recipe_built_from_more_than_its_statement_reads_the_site()
    {
        var unread = PieceReader.Read(Board(Fold.None), Options(Fold.None), Ground).Pieces
            .Select(piece => (piece, Recipe: RecipeCatalogue.Of(piece.Id.Kind)))
            .Where(read => read.piece.Settings is not PlacedPiece && read.Recipe.Build is { } build && !build.From.IsInstanceOfType(read.piece.Settings) && read.Recipe.Reads is null);
        await Assert.That(unread.Select(read => read.piece.Id.Kind)).IsEquivalentTo(Array.Empty<string>());
    }

    [Test]
    public async Task Every_image_of_a_monument_states_the_same_blocks_in_its_own_frame()
    {
        var turned = new Fold(FoldMode.Rot90, 0, 0);
        var goal = new DestroyableIntent { Owner = "red", Anchor = new Pt(80, 9, 10), Materials = "end stone", Shape = new GoalRecipe([new StatedPart("body", [[-1, 0, 0, 121, 0], [2, 1, 0, 121, 0]])]) };
        var pieces = PieceReader.Read(Board(turned) with { Destroyables = [goal], Teams = [.. Teams("red", "blue", "green", "yellow")] }, Options(turned), Ground).Pieces;
        var monuments = pieces.Where(piece => piece.Id.Kind == PieceKinds.Destroyable).ToList();
        await Assert.That(monuments.Count).IsEqualTo(4);
        await Assert.That(monuments.Select(piece => ((DestroyableSettings)piece.Settings!).Parts).Distinct().Count()).IsEqualTo(1);
        await Assert.That(monuments.Select(piece => piece.Placement.Frame.Turn).Distinct().Count()).IsEqualTo(4);
        await Assert.That(pieces.Where(piece => piece.Id.Kind == PieceKinds.Chest && piece.Parent?.Kind == PieceKinds.Destroyable).Select(chest => chest.Placement.Frame.Origin))
            .IsEquivalentTo(monuments.Select(monument => monument.Placement.Frame.Origin));
    }

    [Test]
    public async Task A_mirrored_side_reads_a_flag_whose_banner_swaps_left_and_right()
    {
        var mirrored = new Fold(FoldMode.MirrorX, 0, 0);
        var flag = new FlagIntent { Team = "red", Patterns = [new BannerPattern("bl", "white")], Posts = [new FlagPostIntent { X = 80, Z = 70, Height = new Height.Absolute(9) }] };

        var posts = PieceReader.Read(Board(mirrored) with { Flags = [flag] }, Options(mirrored), Ground).Pieces
            .Where(piece => piece.Id.Kind == PieceKinds.FlagPost).ToList();

        var codes = posts.SelectMany(post => RecipeCatalogue.Build(post).Parts.OfType<StampPart>()).SelectMany(part => part.Tiles ?? [])
            .Select(tile => ((NbtCompound)tile.Get<NbtList>("Patterns")![0]).Get<NbtString>("Pattern")!.Value);
        await Assert.That(codes.Order()).IsEquivalentTo(new[] { "bl", "br" });
    }

    [Test]
    public async Task The_images_of_a_piece_are_built_alike_and_told_apart_by_their_frames()
    {
        var pieces = PieceReader.Read(Board(HalfTurn), Options(HalfTurn), Ground).Pieces;
        var chests = pieces.Where(piece => piece.Id.Kind == PieceKinds.WoolSpawn).ToList();
        await Assert.That(chests.Count).IsEqualTo(2);
        var (first, second) = (RecipeCatalogue.Build(chests[0]), RecipeCatalogue.Build(chests[1]));
        await Assert.That(first.Walk(default).SelectMany(owned => owned.Part.Blocks).Count()).IsEqualTo(second.Walk(default).SelectMany(owned => owned.Part.Blocks).Count());
        await Assert.That(chests[0].Placement.Frame).IsNotEqualTo(chests[1].Placement.Frame);
    }

    [Test]
    public async Task A_piece_carries_the_material_its_document_states()
    {
        var pieces = PieceReader.Read(Board(Fold.None), Options(Fold.None), Ground).Pieces;
        var spawner = pieces.Single(piece => piece.Id.Kind == PieceKinds.Spawner);
        await Assert.That(spawner.Material).IsEqualTo("IRON_BLOCK");
        await Assert.That(RecipeCatalogue.Build(spawner).Walk(spawner.Id).SelectMany(owned => owned.Part.Blocks).Select(block => block.Id).Where(id => id != PgmStudio.Minecraft.Palette.Blocks.Air).Distinct())
            .IsEquivalentTo(new[] { PgmStudio.Minecraft.Palette.Blocks.IronBlock });
    }

    [Test]
    public async Task Every_operation_row_names_a_stage_and_an_operation()
    {
        await Assert.That(OperationTable.Rows.Select(row => row.Stage).Except(BuildStages.All)).IsEmpty();
        await Assert.That(OperationTable.Rows.Select(row => row.Operation).Except(BuildOperations.All)).IsEmpty();
    }

    [Test]
    public async Task Every_statement_an_operation_builds_is_read_from_a_document()
    {
        var stated = StatedRecipes.Kinds.Select((label, index) => RecipedPiece.Of(label, new BlocksRecipe()) with { X = 100, Z = 200 + 10 * index });
        var pieces = PieceReader.Read(Board(HalfTurn), Options(HalfTurn) with { Pieces = [.. Pieces, .. stated] }, Ground).Pieces;
        var flooded = PieceReader.Read(Flooded(HalfTurn), Options(HalfTurn), Ground).Pieces;
        await Assert.That(OperationTable.Rows.Where(row => row.Settings != typeof(GroundSettings)).Except(pieces.Concat(flooded).Select(OperationTable.Of))
            .Select(row => (row.Word, row.Settings))).IsEmpty();
        await Assert.That(pieces.Where(piece => piece.Settings is GroundSettings).Select(piece => piece.Id.Kind).Distinct())
            .IsEquivalentTo(PieceKinds.OfTheGround.Except([PieceKinds.Carve]).Append(PieceKinds.Object));
    }

    [Test]
    [Arguments(null, 2)]
    [Arguments(true, 2)]
    [Arguments(false, 1)]
    public async Task A_recipe_that_does_not_mirror_is_placed_once(bool? mirrors, int copies)
    {
        var pieces = PieceReader.Read(Board(HalfTurn), Options(HalfTurn) with { Pieces = [new ObjectPiece { X = 100, Z = 30, Mirrors = mirrors, Blocks = new BlocksRecipe() }] }, Ground).Pieces;
        await Assert.That(pieces.Count(piece => piece.Settings is RecipedPiece { Blocks: not null })).IsEqualTo(copies);
    }

    [Test]
    public async Task The_reader_lists_its_pieces_stage_by_stage()
    {
        var pieces = PieceReader.Read(Board(HalfTurn), Options(HalfTurn), Ground).Pieces;
        var stages = pieces.Select(piece => Array.IndexOf(BuildStages.All, OperationTable.StageOf(piece))).ToList();
        await Assert.That(stages.SequenceEqual(stages.Order())).IsTrue();
    }

    [Test]
    public async Task Every_reader_row_names_a_field_of_its_document()
    {
        foreach (var row in ReaderTable.Rows)
        {
            var at = row.Document == MapDocumentNames.Intent ? typeof(MapIntent) : typeof(SketchLayout);
            foreach (var name in row.Field.Split('.'))
            {
                var member = at.GetProperties().Single(property => (property.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name ?? JsonNamingPolicy.CamelCase.ConvertName(property.Name)) == name).PropertyType;
                at = member.IsGenericType ? member.GetGenericArguments()[^1] : member;
                if (at == typeof(JsonElement)) at = typeof(DressingDoc);
            }
        }
        await Assert.That(ReaderTable.Rows.Select(row => row.Document).Distinct()).IsEquivalentTo(new[] { MapDocumentNames.Intent, MapDocumentNames.Layout });
    }

    [Test]
    public async Task A_folded_row_lists_one_piece_a_team_and_every_other_row_one()
    {
        var map = PieceReader.Read(Board(HalfTurn), Options(HalfTurn), Ground);
        var flooded = PieceReader.Read(Flooded(HalfTurn), Options(HalfTurn), Ground);
        foreach (var row in ReaderTable.Rows)
        {
            var pieces = row.Pieces(row.Words.Contains(PieceKinds.ZoneWater) ? flooded : map).ToList();
            await Assert.That(pieces.Select(piece => piece.Id.Kind).Except(row.Words)).IsEmpty();
            if (row.Field == "pieces")
            {
                await Assert.That(pieces.Single().Id).IsEqualTo(new PieceId(PieceKinds.Object, "hulk", 0));
                continue;
            }
            var once = !row.Folded || row.Words.Contains(PieceKinds.Outline) || row.Words.Contains(PieceKinds.ZoneWater);
            foreach (var word in row.Words)
                await Assert.That(pieces.Count(piece => piece.Id.Kind == word)).IsEqualTo(once ? 1 : 2).Because($"{row.Field} becomes {word}");
        }
    }

    [Test]
    public async Task The_paint_of_a_copy_stands_in_the_frame_of_that_copy()
    {
        var paint = PieceReader.Read(Board(HalfTurn), Options(HalfTurn), Ground).Pieces.Where(piece => piece.Settings is MapPaint && piece.Id.Kind == PieceKinds.Paint).ToList();
        await Assert.That(paint.Select(piece => (piece.Id.Image, piece.Placement.Frame)))
            .IsEquivalentTo(HalfTurn.Images(default).Select((frame, image) => (image, frame)));
    }

    [Test]
    public async Task Every_piece_read_has_an_id_of_its_own()
    {
        var pieces = PieceReader.Read(Board(HalfTurn), Options(HalfTurn), Ground).Pieces;
        await Assert.That(pieces.Select(piece => piece.Id).Distinct().Count()).IsEqualTo(pieces.Count);
    }

    [Test]
    public async Task A_drawn_piece_of_the_kind_shape_is_listed_once()
    {
        var beacon = new PieceId(PieceKinds.Shape, "beacon", 0);
        var ground = Solved([new DrawnPiece(beacon.Unit, beacon.Kind, ["beacon"])],
            new GroundMove(GroundKinds.Shapes)
            {
                Courses = new Dictionary<Column, CourseSet> { [(0, 0)] = CourseSet.Span(0, 4) },
                Owned = new Dictionary<Column, IReadOnlyList<ColumnPiece>> { [(0, 0)] = [new(beacon, CourseSet.Span(0, 4))] },
            });
        await Assert.That(PieceReader.Read(new MapIntent(), Options(Fold.None), ground).Pieces.Count(piece => piece.Id == beacon)).IsEqualTo(1);
    }

    [Test]
    public async Task A_spawn_and_a_wool_room_are_listed_as_houses_that_state_their_use()
    {
        var board = PieceNames.Assign(Board(Fold.None));
        var pieces = PieceReader.Read(board, Options(Fold.None), Ground).Pieces;
        var stated = board.Spawns.Select(spawn => spawn.Stamp).Concat(board.Wools!.Select(wool => wool.Stamp)).ToList();

        await Assert.That(stated).IsNotEmpty();
        await Assert.That(pieces.Where(piece => piece.Use is not null).Select(piece => (piece.Id, piece.Use)))
            .IsEquivalentTo(stated.Select(id => (id.For(PieceKinds.House), (string?)id.Kind)));
        await Assert.That(pieces.Where(piece => PieceKinds.HouseUses.Contains(piece.Id.Kind))).IsEmpty();
    }

    [Test]
    public async Task What_is_played_in_a_room_is_a_piece_of_the_room()
    {
        var pieces = PieceReader.Read(Board(Fold.None), Options(Fold.None), Ground).Pieces;
        var pad = pieces.Single(piece => piece.Id.Kind == PieceKinds.WoolSpawn);
        await Assert.That(pad.Parent).IsEqualTo(pieces.Single(piece => piece.Use == PieceKinds.WoolRoom).Id);
    }

    [Test]
    public async Task A_marker_is_a_piece_of_the_goal_it_stands_over()
    {
        var pieces = PieceReader.Read(Board(HalfTurn), Options(HalfTurn), Ground).Pieces;
        var markers = pieces.Where(piece => piece.Id.Kind == PieceKinds.Marker).ToList();
        await Assert.That(markers.Select(marker => marker.Id.Unit)).IsEquivalentTo(markers.Select(marker => marker.Parent!.Value is { Kind: PieceKinds.House } room ? room.Unit : $"{marker.Parent.Value.Kind}:{marker.Parent.Value.Unit}"));
        await Assert.That(markers.Select(marker => marker.Parent!.Value.Kind).Distinct())
            .IsEquivalentTo(new[] { PieceKinds.House, PieceKinds.Destroyable, PieceKinds.Core, PieceKinds.ControlPoint });
    }

    [Test]
    public async Task A_map_without_ground_keeps_a_build_height()
    {
        var map = PieceReader.Read(new MapIntent(), Options(Fold.None) with { StackWater = null, Pieces = [], Carves = [] }, BuildGround.Of([]));
        await Assert.That(map.Pieces.Select(piece => piece.Id)).Contains(GroundPieces.Rest);
        await Assert.That(WorldBuilder.BuildOn(map).Standing.MeasuredCeiling).IsEqualTo(BuildCeiling.OverGround);
    }

    [Test]
    public async Task A_piece_whose_parent_is_not_built_is_left_out_and_named()
    {
        var map = PieceReader.Read(new MapIntent(), Options(Fold.None), Ground);
        var log = new WorldProvenance();
        var site = new BuildSite(map, new VoxelWorld(), log, new Standing(map.Intent, log));
        var goal = new Piece(new PieceId(PieceKinds.Destroyable, "gone", 0), new Placement(new Frame((0, 0)), new Height.Absolute(9)), Settings: new DestroyableSettings([new StatedPart("body", [[0, 0, 0, 49, 0]])]), Material: "obsidian");
        var chest = new Piece(new PieceId(PieceKinds.Chest, "destroyable:gone", 0), new Placement(new Frame((0, 0)), new Height.Absolute(5)), goal.Id, Settings: new ChestSettings([]));

        RecipeOperations.Lay(site, [goal with { Placement = goal.Placement with { Height = new Height.Absolute(VoxelWorld.MaxHeight) } }], BuildOperations.Place);
        RecipeOperations.Lay(site, [chest], BuildOperations.Place);
        var said = site.Answers.Single(answer => answer.Rule == ExportRules.WithoutItsParent);
        await Assert.That(said.Severity).IsEqualTo(Severity.Decline);
        await Assert.That(said.SubjectIds).IsEquivalentTo([$"{chest.Id}", $"{goal.Id}"]);
        await Assert.That(log.Listed(chest.Id)).IsNull();

        RecipeOperations.Lay(site, [goal], BuildOperations.Place);
        RecipeOperations.Lay(site, [chest], BuildOperations.Place);
        await Assert.That(site.Answers.Count(answer => answer.Rule == ExportRules.WithoutItsParent)).IsEqualTo(1);
        await Assert.That(log.Listed(chest.Id)).IsNotNull();
    }

    [Test]
    public async Task A_piece_with_the_settings_of_another_recipe_is_refused()
    {
        var chest = new Piece(new PieceId(PieceKinds.Chest, "1", 0), new Placement(new Frame((0, 0)), Height.OnGround), Settings: new CubeSettings(3));
        await Assert.That(() => RecipeCatalogue.Checked(chest)).Throws<ArgumentException>();
        await Assert.That(() => RecipeCatalogue.Checked(chest with { Settings = null })).Throws<ArgumentException>();
    }

    private static IEnumerable<TeamDef> Teams(params string[] ids) => ids.Select(id => new TeamDef { Id = id, Color = id });

    private static BuildOptions Options(Fold fold) => new(
        RoomShells.BuiltIn, MapPaint.Plain with { Images = [.. fold.Images(default)], Themes = [("snowy", ThemePaint.Plain)], Rules = [new PaintRule(new SolidMaterial(13), [], "scree"), new PaintRule(new SolidMaterial(13), [], "road") { Label = PaintLabels.Path }, new PaintRule(new SolidMaterial(13), [], "moss") { Late = true }, new PaintRule(new SolidMaterial(31, 1), [], "tufts") { Grows = true }, new PaintRule(new SolidMaterial(13), [], "trail") { Late = true, Label = PaintLabels.Path }] },
        CarveReader.Of(new SketchLayout
        {
            Symmetry = fold,
            Modifiers = [new SketchModifierJson { Id = "adit", Op = ModifierOps.Shaft, Mask = new ModifierMaskJson { Areas = [new StatedOutline { Type = OutlineKinds.Ellipse, CenterX = 9, CenterZ = 9, Radius = 2 }] } }],
        }.ToJson()),
        Pieces, [], new StackedWater(new Dictionary<Column, WetColumn> { [(0, 0)] = new(4, "tarn") }), new SolidBiome(37), ChestLoadouts.Seeded);

    private static readonly Enclosure Hall = new("hall", LayoutText.GroundId, ["hall"], 1, 8, 2, new Dictionary<Column, int>(),
        new HashSet<Column>(), new HashSet<Column>(), new HashSet<Column>(), new HashSet<Column>(), []);

    private static readonly ColumnSegment[] Solid =
        [.. new[] { (0, 0), (9, 0), (70, 60), (71, 60), (-71, -61), (-72, -61) }.Select(cell => new ColumnSegment(cell.Item1, cell.Item2, 0, cell.Item2 == 0 ? 5 : 9, LayoutText.GroundId))];

    private static readonly DrawnPiece[] Drawn = [new("hulk", PieceKinds.Object, ["hulk"]), Hall.Drawn];

    private static readonly BuildGround Ground = Solved(Drawn,
        new GroundMove(GroundKinds.Shapes)
        {
            Courses = new Dictionary<Column, CourseSet> { [(0, 0)] = CourseSet.Span(0, 4), [(9, 0)] = CourseSet.Span(0, 4) },
            Owned = new Dictionary<Column, IReadOnlyList<ColumnPiece>>
            {
                [(0, 0)] = [new(new PieceId(PieceKinds.Shape, "plate", 0), CourseSet.Span(0, 4))],
                [(9, 0)] = [new(new PieceId(PieceKinds.Shape, "plate", 1), CourseSet.Span(0, 4))],
            },
        },
        new GroundMove(GroundKinds.Room, new PieceId(PieceKinds.Room, SketchRasterizer.RoomsStage, 0)),
        new GroundMove(GroundKinds.Modifier, new PieceId(PieceKinds.Modifier, "hill", 0)),
        new GroundMove(GroundKinds.Fix, new PieceId(PieceKinds.Fix, "corners", 0)), new GroundMove(GroundKinds.Fix, new PieceId(PieceKinds.Fix, "corners", 0)));

    private static BuildGround Solved(IReadOnlyList<DrawnPiece> drawn, params GroundMove[] moves) => new(Solid, drawn, GroundPieces.Split(Solid, moves, drawn),
        Raised: [], Enclosures: [Hall, Hall], PieceImages: new Dictionary<(string Layer, int X, int Z), int>());

    private static readonly PlacedPiece[] Pieces =
    [
        new CloudPiece { X = 100, Z = 10 }, new ObjectPiece { X = 100, Z = 30, Blocks = new BlocksRecipe() },
        new TreePiece { X = 100, Z = 40 }, new BoulderPiece { X = 100, Z = 50 }, new ChestPiece { X = 100, Z = 60 },
        new HousePiece { Wings = [new AuthoredWing([[100, 70], [108, 78]])] },
        new FluidPiece { Outline = new() { Type = OutlineKinds.Polyline, Vertices = [[100, 100], [110, 100]], Radius = 3 } },
    ];

    private static MapIntent Flooded(Fold fold) => Board(fold) with { Build = Board(fold).Build! with { Water = true } };

    private static MapIntent Board(Fold fold) => new()
    {
        Symmetry = fold.Order > 1 ? fold : null,
        Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
        Spawns = [new SpawnIntent { Team = "red", X = 30.5, Z = 30.5, Height = new Height.Absolute(9), Protection = [new Rectangle(20, 20, 41, 41)], House = RoomHouse.Over(new Rectangle(28, 28, 37, 37)), Iron = [IronCube.Around(22.5, 22.5)] }],
        Wools = [new WoolIntent { Owner = "red", Spawn = WoolSpawnIntent.At(new Pt(60.5, 9, 60.5)), Protection = [new Rectangle(50, 50, 71, 71)] }],
        Destroyables = [new DestroyableIntent { Owner = "red", Recipe = "pillar-3", Anchor = new Pt(80, 9, 10) }],
        Cores = [new CoreIntent { Owner = "red", Anchor = new Pt(80, 9, 30), Recipe = "core-5" }],
        ControlPoints = [new ControlPointIntent { Anchor = new Pt(80, 9, 50) }],
        Flags = [new FlagIntent { Team = "red", Posts = [new FlagPostIntent { X = 80, Z = 70, Height = new Height.Absolute(9) }] }],
        Build = new BuildIntent { Areas = [new Rectangle(5, 5, 15, 15)] },
        Walls = [new WallStructure([[10, 90], [16, 90]], 12)],
            IronCubes = [new IronCube(20, 90, true)],
            Chests = [new ChestMarker(30, 90, 180)],
            RedstoneLines = [new RedstoneLine(40, 90, 46, 90)],
        Spawners = [new SpawnerIntent { X = 50.5, Z = 90.5, Height = new Height.Absolute(9), Pad = "iron block" }],
        Shops = [new ShopIntent { Id = "item-shop", Keeper = new ShopkeeperIntent(), Categories = [new ShopCategoryIntent { Id = "blocks", Material = "wood", Items = [new ShopItemIntent { Material = "wood" }] }] }],
        ScoreBoxes = [new ScoreBoxIntent { Team = "red", Box = new BlockCuboid(70, 9, 90, 73, 12, 93) }],
        Observer = new ObserverIntent { X = 0, Z = 0, Height = new Height.Absolute(40) },
    };
}
