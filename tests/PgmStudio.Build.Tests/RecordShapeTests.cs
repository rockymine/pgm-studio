using PgmStudio.Geom;
using System.Reflection;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>The build record stores what stands where and nothing else; a new store or field fails here.</summary>
public class RecordShapeTests
{
    private static readonly string[] Stores = ["_before", "_columns", "_outside", "_pieces", "_steps", "<Stage>k__BackingField"];

    [Test]
    public async Task The_record_keeps_only_its_named_stores()
    {
        var fields = typeof(WorldProvenance).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
            .Select(field => field.Name).Order(StringComparer.Ordinal).ToList();
        await Assert.That(fields).IsEquivalentTo(Stores.Order(StringComparer.Ordinal).ToList());
    }

    [Test]
    public async Task The_record_file_holds_only_its_pieces_and_its_steps()
    {
        var provenance = new WorldProvenance();
        provenance.Lay(0, 0, 4, 4);
        provenance.Paint([(0, 0)], 4, 4, "meadow", "surface");
        provenance.AddStep(new BuildStep(BuildStages.Caves, BuildOperations.Change, new PieceId(PieceKinds.Carve, "cave", 0))
            { Removed = [new StepPart(null, RecordFixtures.Courses([(0, 0)], 4, 4))] });
        var dir = Path.Combine(Path.GetTempPath(), "record-shape-" + Guid.NewGuid().ToString("N"));
        try
        {
            WorldProvenanceFile.Write(provenance, dir);
            using var file = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "provenance.json")));
            var members = file.RootElement.EnumerateObject().Select(member => member.Name).Order(StringComparer.Ordinal).ToList();
            await Assert.That(members).IsEquivalentTo(new[] { "pieces", "steps" });
            var steps = file.RootElement.GetProperty("steps").EnumerateArray().Select(step => string.Join(" ", step.EnumerateObject().Select(member => member.Name)));
            await Assert.That(steps).IsEquivalentTo(new[] { "stage operation piece laid", "stage operation piece coloured", "stage operation piece removed" },
                TUnit.Assertions.Enums.CollectionOrdering.Matching);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task A_step_is_its_stage_operation_piece_and_what_it_did_to_the_blocks()
    {
        var stated = typeof(BuildStep).GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(property => property.SetMethod is not null).Select(property => property.Name);
        await Assert.That(stated).IsEquivalentTo(new[] { "Coloured", "Index", "Laid", "Move", "Operation", "Piece", "Removed", "Stage" });
        await Assert.That(Declared(typeof(StepPart))).IsEquivalentTo(new[] { "Block", "Columns", "Name" });
        await Assert.That(Declared(typeof(ColumnPiece))).IsEquivalentTo(new[] { "Courses", "Part", "Piece" });
        await Assert.That(Declared(typeof(RecordedBlock))).IsEquivalentTo(new[] { "Colour", "Coloured", "Laid", "Part", "Piece" });
    }

    [Test]
    public async Task The_stages_and_the_operations_are_six_words_each()
    {
        await Assert.That(BuildStages.All).IsEquivalentTo(new[] { "ground", "game pieces", "paint", "caves", "fluids", "populate" }, TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(BuildOperations.All).IsEquivalentTo(new[] { "lay", "change", "solve", "paint", "overlay", "place" }, TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_piece_is_its_id_placement_parent_recipe_shape_settings_material_and_use() =>
        await Assert.That(Declared(typeof(Piece))).IsEquivalentTo(new[] { "Id", "Material", "Parent", "Placement", "Recipe", "Settings", "Shape", "Use" });

    [Test]
    public async Task The_piece_list_survives_the_file_in_its_order()
    {
        var spawn = new PieceId(PieceKinds.House, "red", 0);
        Piece[] listed =
        [
            new(new PieceId(PieceKinds.WoolMonument, "red:0", 0), new Placement(new Frame((3, -4)), new Height.Absolute(9)), spawn),
            new(spawn, new Placement(new Frame((0, 0)), new Height.Local(0)), Use: PieceKinds.Spawn),
            new(new PieceId(PieceKinds.Tree, "oak-1", 1), new Placement(new Frame((0, 0), Turn.Clockwise), Height.OnGround), Recipe: "oak-great-3", Material: "stained clay:4"),
        ];
        var provenance = new WorldProvenance();
        foreach (var piece in listed) provenance.List(piece);
        var dir = Path.Combine(Path.GetTempPath(), "record-pieces-" + Guid.NewGuid().ToString("N"));
        try
        {
            WorldProvenanceFile.Write(provenance, dir);
            var read = WorldProvenanceFile.TryRead(dir)!;
            await Assert.That(read.Pieces.SequenceEqual(listed)).IsTrue();
            await Assert.That(read.ChildrenOf(spawn).Single()).IsEqualTo(listed[0]);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task A_line_a_piece_was_drawn_as_survives_the_file()
    {
        var stroke = new PieceId(PieceKinds.Path, "road", 0);
        var line = Shape.Line([[0, 0], [9, 0], [9, 6]], 2);
        var provenance = new WorldProvenance();
        provenance.List(new Piece(stroke, new Placement(new Frame((0, 0)), Height.OnGround), Shape: line));
        var dir = Path.Combine(Path.GetTempPath(), "record-line-" + Guid.NewGuid().ToString("N"));
        try
        {
            WorldProvenanceFile.Write(provenance, dir);
            var read = WorldProvenanceFile.TryRead(dir)!.Pieces.Single().Shape!;
            await Assert.That(read.HalfWidth).IsEqualTo(2);
            await Assert.That(read.Centreline().SequenceEqual(line.Centreline())).IsTrue();
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task The_pieces_laying_a_part_are_the_listed_ones_a_step_of_which_laid_it()
    {
        var paved = new PieceId(PieceKinds.Path, "paved", 0);
        var painted = new PieceId(PieceKinds.Path, "painted", 0);
        var provenance = new WorldProvenance();
        provenance.Road(paved, [(0, 0), (1, 0)], 4);
        provenance.Path(painted, [(0, 5), (1, 5)]);
        provenance.Lay(0, 5, 4, 4, painted, "border");
        provenance.Lay(0, 9, 4, 4, new PieceId(PieceKinds.Path, "unlisted", 0), StampParts.Paving);

        await Assert.That(provenance.PiecesLaying(StampParts.Paving).Select(piece => piece.Id)).IsEquivalentTo(new[] { paved });
    }

    [Test]
    public async Task A_column_is_shaped_by_the_last_ground_step_that_is_not_the_undivided_ground()
    {
        var hill = new PieceId(PieceKinds.Path, "hill", 0);
        var provenance = new WorldProvenance();
        provenance.LayRect(0, 0, 2, 0, 0, 5, new PieceId(PieceKinds.Ground, "ground", 0));
        provenance.AddStep(new BuildStep(BuildStages.Ground, BuildOperations.Lay, hill)
            { Laid = [new StepPart(null, new Dictionary<Column, CourseSet> { [(1, 0)] = CourseSet.Span(6, 8) })] });
        var shapedBy = provenance.ShapedBy();

        await Assert.That(shapedBy((1, 0))?.Piece).IsEqualTo(hill);
        await Assert.That(shapedBy((0, 0))).IsNull();
    }

    [Test]
    public async Task An_owner_that_was_not_placed_is_no_piece_of_the_list()
    {
        var crate = new PieceId(PieceKinds.Object, "crate", 0);
        var provenance = new WorldProvenance();
        provenance.Lay(0, 0, 4, 4, crate);
        var dir = Path.Combine(Path.GetTempPath(), "record-owner-" + Guid.NewGuid().ToString("N"));
        try
        {
            WorldProvenanceFile.Write(provenance, dir);
            var read = WorldProvenanceFile.TryRead(dir)!;
            await Assert.That(read.Pieces).IsEmpty();
            await Assert.That(read.TopAt(0, 0)?.Piece).IsEqualTo(crate);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task A_piece_laid_twice_keeps_its_first_placement()
    {
        var id = new PieceId(PieceKinds.Spawn, "red", 0);
        var provenance = new WorldProvenance();
        provenance.List(new Piece(id, new Placement(new Frame((1, 1)), Height.OnGround)));
        provenance.List(new Piece(id, new Placement(new Frame((2, 2)), Height.OnGround)));
        await Assert.That(provenance.Pieces.Single().Placement.Frame.Origin).IsEqualTo(new Column(1, 1));
    }

    private static List<string> Declared(Type type) => [.. type.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
        .Where(property => property.GetMethod?.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute)) == true)
        .Select(property => property.Name).Order(StringComparer.Ordinal)];

    [Test]
    public async Task A_recipe_is_its_parts_and_a_part_its_blocks_or_a_recipe_set_in()
    {
        await Assert.That(Declared(typeof(PgmStudio.Build.Place.Stamp))).IsEquivalentTo(new[] { "Parts" });
        await Assert.That(Declared(typeof(PgmStudio.Build.Place.StampPiece))).IsEquivalentTo(new[] { "Name" });
        await Assert.That(Declared(typeof(PgmStudio.Build.Place.StampPart))).IsEquivalentTo(new[] { "Blocks", "Colours", "Masks", "Tiles" });
        await Assert.That(Declared(typeof(Placement))).IsEquivalentTo(new[] { "Frame", "Height", "Writes" });
        await Assert.That(Declared(typeof(PgmStudio.Build.Place.StampInStamp))).IsEquivalentTo(new[] { "Frame", "Inner", "Piece", "Y" });
    }
}
