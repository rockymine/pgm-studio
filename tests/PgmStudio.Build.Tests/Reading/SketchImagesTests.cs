using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

/// <summary>The reader makes the team images of a sketch: each shape on the images its layer sets it on, and each mask on the images it states.</summary>
public sealed class SketchImagesTests
{
    private static SketchShape Plate(string id, double minX) =>
        new() { Id = id, Type = "rectangle", MinX = minX, MinZ = 0, MaxX = minX + 2, MaxZ = 1, Height = 3 };

    private static SketchImages Board(bool groups)
    {
        var layout = new SketchLayout
        {
            Symmetry = new Fold(FoldMode.MirrorX),
            Layers =
            [
                new SketchLayer
                {
                    Id = "land",
                    Layout = new SketchShapes
                    {
                        Shapes = [Plate("both", 4), Plate("once", 10)],
                        Groups = groups ? [new SketchGroup { Id = "sides", Mirrors = true, ShapeIds = ["both"] }] : [],
                    },
                },
            ],
        };
        return new SketchImages(layout);
    }

    private static List<(string Id, double West)> Standing(SketchImages sketch) =>
        [.. sketch.Of(sketch.Layers[0], sketch.Layers[0].Shapes).Select(made => (made.Shape.Id, made.Copy.MinX ?? made.Copy.Vertices!.Min(vertex => vertex[0])))];

    [Test]
    public async Task A_shape_of_a_mirroring_group_stands_on_every_image_and_another_once() =>
        await Assert.That(Standing(Board(groups: true))).IsEquivalentTo(new[] { ("both", 4.0), ("both", -6.0), ("once", 10.0) });

    [Test]
    public async Task On_a_layer_without_groups_every_shape_stands_on_every_image() =>
        await Assert.That(Standing(Board(groups: false)).Count(made => made.Id == "once")).IsEqualTo(2);

    [Test]
    public async Task An_image_of_a_shape_is_made_once_and_image_zero_is_the_shape()
    {
        var sketch = Board(groups: true);
        var shape = sketch.Layers[0].Shapes[0];

        await Assert.That(sketch.Of(shape, 0)).IsSameReferenceAs(shape);
        await Assert.That(sketch.Of(shape, 1)).IsSameReferenceAs(sketch.Of(shape, 1));
    }

    [Test]
    [Arguments(true, 2)]
    [Arguments(false, 1)]
    public async Task A_mask_covers_the_images_it_states(bool mirrors, int areas)
    {
        var mask = new ModifierMaskJson { Mirror = mirrors, Areas = [new StatedOutline { Type = OutlineKinds.Ellipse, CenterX = 8, CenterZ = 0, Radius = 3 }] };

        await Assert.That(Board(groups: true).Of(mask).Count).IsEqualTo(areas);
    }

    [Test]
    [Arguments(true, 0, -8)]
    [Arguments(false, 0, -8)]
    [Arguments(false, 20, 8)]
    public async Task A_mask_on_its_own_image_reads_one_half_and_another_reads_each_place(bool mirrors, double centreX, double stands)
    {
        var mask = new ModifierMaskJson { Mirror = mirrors, Areas = [new StatedOutline { Type = OutlineKinds.Ellipse, CenterX = centreX, CenterZ = 0, Radius = 9 }] };
        var area = Board(groups: true).Of(mask)[0];

        await Assert.That(area.ToDrawn(-8, 2).X).IsEqualTo(-8);
        await Assert.That(area.ToDrawn(8, 2).X).IsEqualTo(stands);
    }

    [Test]
    [Arguments("point")]
    [Arguments("line")]
    [Arguments("blob")]
    public async Task A_mask_area_of_a_kind_no_mask_has_covers_nothing(string kind)
    {
        var mask = new ModifierMaskJson { Areas = [new StatedOutline { Type = kind, CenterX = 8, CenterZ = 0, Radius = 3, Vertices = [[3, 5], [9, 5], [9, 9]] }] };

        await Assert.That(Board(groups: true).Of(mask)).IsEmpty();
    }

    private static MaskArea Covered(StatedOutline area) => Board(groups: true).Of(new ModifierMaskJson { Mirror = false, Areas = [area] }).Single();

    [Test]
    public async Task A_mask_area_with_curved_edges_covers_what_a_ground_shape_of_the_same_outline_does()
    {
        var area = new StatedOutline
        {
            Type = OutlineKinds.Polygon, Vertices = [[0, 0], [20, 0], [20, 20], [0, 20]],
            Controls = new() { ["0"] = new() { Out = [6, -9] }, ["1"] = new() { In = [14, -9] } },
        };
        var covered = Covered(area).Cells().Select(cell => cell.Column).ToHashSet();

        await Assert.That(covered).Contains((10, -4));
        await Assert.That(covered.SetEquals(OutlineReader.ShapeOf(area)!.Cells())).IsTrue();
    }

    [Test]
    public async Task A_rectangle_mask_is_strongest_in_its_middle_and_fades_to_its_edges()
    {
        var area = Covered(new() { Type = OutlineKinds.Rectangle, MinX = 0, MinZ = 0, MaxX = 20, MaxZ = 10 });

        await Assert.That(area.Cells().Count()).IsEqualTo(200);
        await Assert.That(area.E(10, 5)).IsLessThan(area.E(10, 2));
        await Assert.That(area.E(10, 0)).IsEqualTo(1);
        await Assert.That(area.E(10, -3)).IsGreaterThan(1);
    }

    [Test]
    public async Task Every_drawn_piece_is_named_once_the_stated_ones_first_with_its_kind()
    {
        var sketch = SketchImages.Parse("""
            {"pieces":[{"id":"keep","kind":"tree"}],
             "layers":[{"id":"a","piece":"mast"},{"id":"b","piece":"keep"},{"id":"c","piece":"mast"},{"id":"d"}]}
            """);

        await Assert.That(sketch.PieceIds).IsEquivalentTo(["keep", "mast"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(sketch.KindOf("keep")).IsEqualTo(PgmStudio.Vocabulary.PieceKinds.Tree);
        await Assert.That(sketch.KindOf("mast")).IsEqualTo(PgmStudio.Vocabulary.PieceKinds.Object);
    }

    [Test]
    public async Task A_text_that_will_not_read_draws_nothing_where_that_is_asked_and_throws_elsewhere()
    {
        await Assert.That(SketchImages.Stated("not a layout").Layers).IsEmpty();
        await Assert.That(SketchImages.Stated("not a layout").Modifiers).IsEmpty();
        await Assert.That(() => SketchImages.Parse("not a layout")).Throws<System.Text.Json.JsonException>();
    }
}
