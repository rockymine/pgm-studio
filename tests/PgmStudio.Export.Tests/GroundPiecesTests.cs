using PgmStudio.Build.Recipes.Enclosures;
using PgmStudio.Build.Lay;
using PgmStudio.Build;
using PgmStudio.Build.Builder;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Export.Tests;

/// <summary>The moves of a solved ground, split among its pieces.</summary>
public sealed class GroundPiecesTests
{
    // Land with a tower over it and a hole beside it, a hall under it, a hill raised on it and a kiln seated in it.
    private const string Board = """
        {"things":[{"id":"kiln","kind":"object"}],"layers":[
          {"id":"ground","base_y":0,"layout":{"shapes":[
            {"id":"land","type":"rectangle","operation":"add","min_x":-30,"min_z":4,"max_x":30,"max_z":70,"height":12},
            {"id":"tower","type":"rectangle","operation":"add","min_x":12,"min_z":10,"max_x":18,"max_z":16,"height":20},
            {"id":"hole","type":"rectangle","operation":"subtract","min_x":16,"min_z":14,"max_x":22,"max_z":20},
            {"id":"step","type":"rectangle","operation":"add","min_x":-28,"min_z":56,"max_x":-20,"max_z":64,"height_mode":"level","height":5},
            {"id":"lane","type":"polygon","operation":"enclose","floor":0,"height":8,
              "vertices":[[-4,20],[5,20],[5,50],[-4,50]],"entries":[{"edge":0,"width":5,"rise":4}]}],
           "groups":[]}},
          {"id":"kiln-base","base_y":0,"seat":"ground","thing":"kiln","layout":{"shapes":[
            {"id":"base","type":"rectangle","operation":"add","min_x":10,"min_z":12,"max_x":14,"max_z":15,"height":4}],
           "groups":[]}}],
         "modifiers":[{"id":"hill","op":"level","top":17,"inner":1,"outer":3,
           "mask":{"areas":[{"type":"polygon","vertices":[[-24,8],[-12,8],[-12,18],[-24,18]]}],"mirror":false}}]}
        """;

    private static readonly MapIntent Turned = new() { Symmetry = new Fold(FoldMode.Rot180) };

    // A gate of two legs under a beam and a post under the land, each with its turned copy.
    private const string Gate = """
        {"things":[{"id":"gate","kind":"object"},{"id":"prop","kind":"object"}],"layers":[
          {"id":"ground","base_y":0,"layout":{"shapes":[
            {"id":"land","type":"rectangle","operation":"add","min_x":-20,"min_z":4,"max_x":20,"max_z":40,"height":12}],"groups":[]}},
          {"id":"legs","base_y":12,"thing":"gate","layout":{"shapes":[
            {"id":"left","type":"rectangle","operation":"add","min_x":0,"min_z":10,"max_x":2,"max_z":13,"height":6},
            {"id":"right","type":"rectangle","operation":"add","min_x":9,"min_z":10,"max_x":11,"max_z":13,"height":6}],"groups":[]}},
          {"id":"beam","base_y":18,"thing":"gate","layout":{"shapes":[
            {"id":"top","type":"rectangle","operation":"add","min_x":0,"min_z":10,"max_x":11,"max_z":13,"height":2}],"groups":[]}},
          {"id":"timber","base_y":3,"thing":"prop","layout":{"shapes":[
            {"id":"post","type":"rectangle","operation":"add","min_x":-10,"min_z":20,"max_x":-9,"max_z":21,"height":4}],"groups":[]}}]}
        """;

    [Test]
    [Arguments("gate", 2 * (2 * 2 * 3 * 6 + 11 * 3 * 2))]
    [Arguments("prop", 2 * 4)]
    public async Task A_thing_is_recorded_with_every_block_of_every_layer(string thing, int blocks)
    {
        var map = PieceReader.Read(Gate, Turned);
        var piece = map.Ground.DrawnPieces.Single(drawn => drawn.Id == thing);
        var recorded = WorldBuilder.BuildOn(map).Provenance.WholeOf(new PieceId(piece.Kind, piece.Id, 0));

        await Assert.That(recorded.Sum(column => column.Value.Courses().Count())).IsEqualTo(blocks);
    }

    [Test]
    public async Task The_moves_of_the_pieces_put_together_are_the_moves_the_ground_was_solved_by()
    {
        var ground = BuildGround.OfSketch(Board);
        var whole = ground.WholeMoves();
        var solved = SketchRasterizer.GroundHistory(Board);
        var solid = ground.Columns.Select(run => run.Cell).ToHashSet();

        await Assert.That(new[] { GroundKinds.Shapes, GroundKinds.Modifier, GroundKinds.Fix, GroundKinds.Seat, GroundKinds.Enclosure }.Except(solved.Select(move => move.Kind))).IsEmpty();
        await Assert.That(whole.Select(Heading)).IsEquivalentTo(solved.Select(Heading));
        foreach (var (move, put) in solved.Zip(whole))
        {
            await Assert.That(Told(put.Courses, solid)).IsEquivalentTo(Told(move.Courses, solid)).Because(move.Name);
            await Assert.That(Told(put.Removed, solid)).IsEquivalentTo(Told(move.Removed, solid)).Because(move.Name);
            await Assert.That(put.Drawn).IsEquivalentTo(move.Drawn);
        }
    }

    [Test]
    public async Task A_column_that_ends_empty_is_laid_by_the_shape_before_the_cut_takes_it()
    {
        var ground = BuildGround.OfSketch(Board);
        var cell = new Column(20, 18);
        await Assert.That(ground.Columns.Any(run => run.Cell == cell)).IsFalse();

        var touched = ground.PieceMoves.Where(move => move.Courses.ContainsKey(cell) || move.Removed.ContainsKey(cell)).ToList();

        await Assert.That(touched.Any(move => move.Courses.ContainsKey(cell))).IsTrue();
        await Assert.That(touched.Any(move => move.Removed.ContainsKey(cell))).IsTrue();
    }

    [Test]
    public async Task Every_move_of_the_ground_is_carried_by_the_one_piece_it_names()
    {
        var map = PieceReader.Read(Board, Turned);
        var carried = map.Pieces.Where(piece => piece.Settings is ILaysGround).SelectMany(piece => ((ILaysGround)piece.Settings!).Moves.Select(move => (piece.Id, move))).ToList();

        await Assert.That(carried.All(one => one.Id == one.move.Piece)).IsTrue();
        await Assert.That(carried.Select(one => one.move.Turn).Order()).IsEquivalentTo(Enumerable.Range(0, map.Ground.PieceMoves.Count));
        var hall = map.Pieces.Single(piece => piece.Id.Kind == PieceKinds.Enclosure);
        await Assert.That(((EnclosureSettings)hall.Settings!).Moves.Any(move => move.Courses.Count > 0)).IsTrue();
        var steps = WorldBuilder.BuildOn(map with { Options = map.Options with { StopAfter = BuildStages.Ground } }).Provenance.Steps;
        await Assert.That(steps.Select(step => step.Piece)).IsEquivalentTo(
            carried.Select(one => one.move).Where(move => move.Courses.Count + move.Removed.Count > 0).OrderBy(move => move.Turn).Select(move => move.Piece));
    }

    private static (string, string, PieceId?, string?, GroundHold, GroundHold, int) Heading(GroundMove move) =>
        (move.Name, move.Kind, move.Maker, move.Part, move.Hold, move.Reach, move.Sides.Count);

    private static List<(Column, CourseSet)> Told(IReadOnlyDictionary<Column, CourseSet> courses, HashSet<Column> solid) =>
        [.. courses.Where(column => solid.Contains(column.Key) && !column.Value.IsEmpty).Select(column => (column.Key, column.Value)).OrderBy(column => (column.Key.X, column.Key.Z))];
}
