using PgmStudio.Build.Paint;
using PgmStudio.Build.Change;
using System.Text.Json;
using PgmStudio.Build.Brushes;
using PgmStudio.Build.Lay;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>A sketch with every team image of what it draws, each made once, when it is first asked for.</summary>
/// <param name="layout">The sketch as it is stated.</param>
public sealed class SketchImages(SketchLayout? layout)
{
    private readonly Dictionary<SketchShape, SketchShape[]> shapes = new(ReferenceEqualityComparer.Instance);
    private readonly IReadOnlyList<Frame> frames = layout.Fold().Copies;

    /// <summary>The sketch a layout's text states; a text that will not read throws.</summary>
    public static SketchImages Parse(string layoutJson) => new(SketchLayout.Parse(layoutJson));

    /// <summary>The sketch a layout's text states, one that draws nothing where the text will not read.</summary>
    public static SketchImages Stated(string layoutJson) => new(SketchLayout.Stated(layoutJson));

    /// <summary>The document the sketch was read from, as bytes that are equal for equal documents.</summary>
    internal byte[] Document => JsonSerializer.SerializeToUtf8Bytes(layout, SketchLayout.Json);

    /// <summary>The symmetry the images are made by, for comparing a column with its image.</summary>
    public Fold Fold { get; } = layout.Fold();

    /// <summary>The layers, in draw order.</summary>
    public IReadOnlyList<SketchLayer> Layers { get; } = OnFold(SketchLayout.Stack(layout), layout.Fold());

    /// <summary>The modifiers of the stack, in the order they run, the ones switched off among them.</summary>
    public IReadOnlyList<SketchModifierJson> Modifiers => layout?.Modifiers ?? [];

    /// <summary>How many of the ground's fixes run, or null for all of them.</summary>
    public int? Fixes => layout?.Fixes;

    /// <summary>The id of every piece drawn from layers: the stated ones, then the ones only a layer names.</summary>
    public IReadOnlyList<string> PieceIds =>
        [.. (layout?.DrawnPieces ?? []).Select(piece => piece.Id).OfType<string>().Where(id => id.Length > 0)
            .Concat(Layers.Where(layer => layer.OfPiece).Select(layer => layer.Piece!)).Distinct(StringComparer.Ordinal)];

    /// <summary>What kind of piece <paramref name="id"/> is.</summary>
    public string KindOf(string id) => layout?.KindOf(id) ?? PieceKinds.Object;

    /// <summary>A modifier as the ground solve runs it, or null where it is off or moves no ground.</summary>
    internal ModifierSpec? Run(SketchModifierJson modifier) => modifier.Off ? null : ModifierReader.SpecOf(modifier, Of(modifier.Mask));

    /// <summary>The number of each image beyond the drawn one.</summary>
    public IEnumerable<int> Further => Enumerable.Range(1, frames.Count);

    /// <summary>Whether <paramref name="layer"/> sets <paramref name="shape"/> on every image.</summary>
    public static bool Mirrors(SketchLayer layer, string shape) =>
        layer.Groups.Count == 0 || layer.Groups.Any(group => group.Mirrors && group.ShapeIds.Contains(shape));

    /// <summary>The columns of a shape without copies; one that is its own image takes every image of its columns.</summary>
    internal static IEnumerable<Column> DrawnOnce(Shape shape, Fold fold)
    {
        if (shape.Kind != ShapeKind.Area || fold.SelfImage(shape.Outline) is null) return shape.Cells();
        var cells = shape.Cells().ToList();
        return cells.Concat(fold.Copies.SelectMany(image => cells.Select(cell => (Column)image.ToMap(cell)))).Distinct();
    }

    /// <summary>What <paramref name="shape"/> is on <paramref name="image"/>, itself on image zero; a line is carried as its band.</summary>
    public SketchShape Of(SketchShape shape, int image)
    {
        if (image == 0) return shape;
        if (!shapes.TryGetValue(shape, out var made)) shapes[shape] = made = new SketchShape[frames.Count];
        return made[image - 1] ??= Carried(shape, frames[image - 1]);
    }

    /// <summary>Each of <paramref name="drawn"/> with every image <paramref name="layer"/> sets it on, the drawn one first.</summary>
    public IEnumerable<(SketchShape Shape, SketchShape Copy)> Of(SketchLayer layer, IEnumerable<SketchShape> drawn) =>
        drawn.SelectMany(shape => (Mirrors(layer, shape.Id) ? Further.Prepend(0) : [0]).Select(image => (shape, Of(shape, image))));

    /// <summary>An enclosure with every image <paramref name="layer"/> sets it on, the drawn one first.</summary>
    public IReadOnlyList<Enclosure> Of(SketchLayer layer, Enclosure enclosure) =>
        [enclosure, .. Mirrors(layer, enclosure.Id) ? frames.Select(enclosure.Image) : []];

    /// <summary>The areas of <paramref name="mask"/> on every image it is set on.</summary>
    public IReadOnlyList<MaskArea> Of(ModifierMaskJson? mask)
    {
        var areas = AreasOf(mask);
        return mask?.Mirror == true ? MaskArea.Fanned(areas, Fold) : areas;
    }

    /// <summary>A place on every image.</summary>
    public IReadOnlyList<MaskArea> Of(MaskArea place) => MaskArea.Fanned([place], Fold);

    /// <summary>What the outline of a paint rule covers on each image, a polyline curved as a drawn line is; none where it draws nothing.</summary>
    public IReadOnlyList<PaintedArea> Of(PaintOutlineJson outline)
    {
        if (OutlineReader.ShapeOf(outline) is not { } shape) return [];
        var line = shape.Kind == ShapeKind.Line ? Centreline.Of(shape.Points) : null;
        var drawn = line is null ? shape : Shape.Line(line, outline.Radius!.Value, EndsNamed.GetValueOrDefault(outline.Ends ?? ""));
        var cells = drawn.Cells().Select(cell => (Column)cell).ToList();
        var middle = line?.Select(point => Column.Holding(point[0], point[1])).ToList();
        return
        [
            Area(cells, middle), .. frames.Select(image => Area([.. cells.Select(cell => (Column)image.ToMap(cell))], middle?.ConvertAll(cell => (Column)image.ToMap(cell)))),
        ];

        PaintedArea Area(List<Column> ground, List<Column>? along) => new(Columns.Of(ground), along is null ? null : Shape.Line([.. along], outline.Radius!.Value));
    }

    /// <summary>The words for the ends of a line.</summary>
    internal static readonly IReadOnlyDictionary<string, LineEnds> EndsNamed =
        Enum.GetValues<LineEnds>().ToDictionary(ends => ends.ToString().ToLowerInvariant());

    /// <summary>The areas of <paramref name="mask"/> as they are drawn, each with the images it is set on.</summary>
    public IReadOnlyList<CarveArea> CarvedBy(ModifierMaskJson? mask) =>
        [.. AreasOf(mask).Select(area => new CarveArea(area, mask?.Mirror == true ? area.OwnImages(Fold) : [0]))];

    private static List<MaskArea> AreasOf(ModifierMaskJson? mask) => [.. (mask?.Areas ?? []).OfType<StatedOutline>().Select(ModifierReader.AreaOf).OfType<MaskArea>()];

    private static IReadOnlyList<SketchLayer> OnFold(IReadOnlyList<SketchLayer> layers, Fold fold)
    {
        foreach (var layer in layers)
            foreach (var shape in layer.Shapes)
                shape.DrawnOnceOn = fold.Order > 1 && !Mirrors(layer, shape.Id) ? fold : null;
        return layers;
    }

    private SketchShape Carried(SketchShape shape, Frame image)
    {
        if (SketchSolids.Is(shape)) return SketchSolids.Mirror(shape, image);
        var thickness = new Lazy<Func<double, double, double>>(() => SketchRasterizer.HeightFn(shape, Fold));
        double[] At(double[] point)
        {
            if (point is not { Length: >= 2 }) return point;
            var (x, z) = image.ToMap(point[0], point[1]);
            return [x, z];
        }
        OutlineControl Handle(OutlineControl drawn) => new() { In = drawn.In is { } into ? At(into) : null, Out = drawn.Out is { } away ? At(away) : null };
        var carried = new ShapeImage(
            () => SketchRasterizer.CellsOf(shape).Select(cell => (Column)image.ToMap(cell)),
            (x, z) => { var (fromX, fromZ) = image.ToLocal(x, z); return thickness.Value(fromX, fromZ); });
        var mode = SketchRasterizer.StandingMode(shape) ?? shape.HeightMode;
        if (shape.Type == ShapeKinds.Polygon && shape.Vertices is { } vertices)
            return new SketchShape
            {
                Image = carried,
                Id = shape.Id, Type = shape.Type, Operation = shape.Operation, Override = shape.Override,
                Vertices = [.. vertices.Select(At)], Controls = shape.Controls?.ToDictionary(control => control.Key, control => Handle(control.Value)),
                AnchorHeights = shape.AnchorHeights, Height = shape.Height, Floor = shape.Floor,
                HeightMode = mode, Skirt = shape.Skirt, ReliefScope = shape.ReliefScope, Theme = shape.Theme,
                Material = shape.Material, Points = shape.Points,
            };
        return new SketchShape
        {
            Image = carried,
            Id = shape.Id, Type = ShapeKinds.Polygon, Operation = shape.Operation, Override = shape.Override,
            Vertices = [.. SketchRasterizer.ShapeOf(shape).Outline.Select(At)], Height = shape.Height, Floor = shape.Floor,
            HeightMode = mode, Skirt = shape.Skirt, ReliefScope = shape.ReliefScope, Theme = shape.Theme,
            Material = shape.Material,
        };
    }
}
