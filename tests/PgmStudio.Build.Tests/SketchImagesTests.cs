using PgmStudio.Build.Reading;
using PgmStudio.Geom;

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
        var mask = new ModifierMaskJson { Mirror = mirrors, Areas = [new MaskAreaJson { At = [8, 0], Rx = 3, Rz = 3 }] };

        await Assert.That(Board(groups: true).Of(mask).Count).IsEqualTo(areas);
    }

    [Test]
    [Arguments("point")]
    [Arguments("rectangle")]
    [Arguments("polyline")]
    [Arguments("blob")]
    public async Task A_mask_area_of_a_kind_no_mask_has_covers_nothing(string kind)
    {
        var mask = new ModifierMaskJson { Areas = [new MaskAreaJson { Kind = kind, At = [8, 0], Rx = 3, Points = [[3, 5], [9, 5], [9, 9]], Width = 4 }] };

        await Assert.That(Board(groups: true).Of(mask)).IsEmpty();
    }

    [Test]
    public async Task Every_drawn_piece_is_named_once_the_stated_ones_first_with_its_kind()
    {
        var sketch = SketchImages.Parse("""
            {"things":[{"id":"keep","kind":"tree"}],
             "layers":[{"id":"a","thing":"mast"},{"id":"b","thing":"keep"},{"id":"c","thing":"mast"},{"id":"d"}]}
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
