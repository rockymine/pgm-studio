using System.Globalization;
using PgmStudio.Build.Brushes;
using PgmStudio.Build.Lay;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Reading;

/// <summary>Reads the props of the layout into pieces, a copy for every side of the symmetry.</summary>
public static class PropPieces
{
    /// <summary>The pieces of every prop of one kind; a prop without an id takes its place in the list.</summary>
    public static IEnumerable<Piece> Of(ReadMap map, string word) =>
        map.Options.Props.SelectMany((prop, index) => PlacedProp.PieceOf(prop) == word
            ? Copies(prop, new PieceId(word, prop.Id is { Length: > 0 } id ? id : index.ToString(CultureInfo.InvariantCulture), 0), map.Fold)
                .Select(piece => prop is RecipeProp { Room: { } room } ? piece with { Parent = RoomObjects.HouseOf(map, room, piece) } : piece)
            : []);

    /// <summary>One prop as a piece on every side of the symmetry.</summary>
    internal static IEnumerable<Piece> Copies(PlacedProp prop, Fold fold) => Copies(prop, new PieceId(PlacedProp.PieceOf(prop), "0", 0), fold);

    private static IEnumerable<Piece> Copies(PlacedProp prop, PieceId id, Fold fold)
    {
        var line = prop is StrokeProp { Points.Count: > 1 } stroke ? stroke.Line() : null;
        var height = (prop as IPointPlacement)?.Height ?? Height.OnGround;
        var frame = FrameOf(prop, line);
        return (prop is RecipeProp { Mirrors: false } ? [frame] : fold.Images(frame)).Select((image, copy) => new Piece(id.At(copy),
            new Placement(image, height, WritesOf(prop)), Recipe: RecipeOf(prop),
            Shape: line is null ? null : Shape.Line([.. fold.ImageRing(line, copy).Select(ColumnOf)], ((StrokeProp)prop).Radius), Settings: prop));
    }

    private static Frame FrameOf(PlacedProp prop, List<double[]>? line) => prop switch
    {
        IPointPlacement point => point.ToFrame(),
        HouseProp house when house.Plan() is { } plan => new Frame(plan.Bounds.Centre),
        StrokeProp when line is not null => new Frame(ColumnOf(line[0])),
        FluidProp fluid => fluid.ToFrame(),
        FloraProp { Outline: { } outline } when OutlineReader.ShapeOf(outline) is { } drawn => new Frame(ColumnOf(drawn.Points[0])),
        _ => default,
    };

    private static Column ColumnOf(double[] point) => Column.Holding(point[0], point[1]);

    private static Writes WritesOf(PlacedProp prop) => prop switch
    {
        BoulderProp or RecipeProp { Style.Label: PieceKinds.Boulder or PieceKinds.Object } => Writes.Wade,
        ChestProp or TreeProp or RecipeProp or FloraProp or CloudProp => Writes.Yield,
        _ => Writes.Replace,
    };

    private static string? RecipeOf(PlacedProp prop) => prop switch
    {
        HouseProp house => Named(house.StyleKey),
        BoulderProp boulder => Named(boulder.StyleKey),
        TreeProp tree => Named(tree.StyleKey),
        RecipeProp stated => Named(stated.StyleKey),
        _ => null,
    };

    private static string? Named(string key) => key.Length > 0 ? key : null;

    /// <summary>The columns the props and drawn pieces of some kinds cover, copies included.</summary>
    public static Columns Covered(string layoutJson, Fold fold, IReadOnlyList<string> kinds) => CoveredByProps(layoutJson, fold, kinds).Union(CoveredByDrawn(layoutJson, kinds));

    private static Columns CoveredByDrawn(string layoutJson, IReadOnlyList<string> kinds)
    {
        var layers = SketchRasterizer.DrawnPieces(layoutJson).Where(piece => kinds.Contains(piece.Kind)).SelectMany(piece => piece.Layers).ToHashSet(StringComparer.Ordinal);
        return layers.Count == 0 ? Columns.Empty : Columns.Of(SketchRasterizer.RasterizeColumns(layoutJson).Where(run => layers.Contains(run.Layer)).Select(run => run.Cell));
    }

    private static Columns CoveredByProps(string layoutJson, Fold fold, IReadOnlyList<string> kinds)
    {
        IReadOnlyList<PlacedProp> props;
        try { props = DressingScope.PropsOf(layoutJson); }
        catch (DressingParseException) { return Columns.Empty; }
        return Columns.Of(props.Where(prop => kinds.Contains(PlacedProp.PieceOf(prop))).SelectMany(prop =>
        {
            var drawn = CoveredBy(prop).ToList();
            var copies = new PropCopies<PlacedProp>(prop, [.. Copies(prop, fold)]);
            return copies.Carries.SelectMany(carry => drawn.Select(cell => (Column)carry.ToMap(cell)));
        }));
    }

    private static IEnumerable<Column> CoveredBy(PlacedProp prop) => prop switch
    {
        StrokeProp path => StrokeFill.Cells(path.Points, path.Radius, path.Style, path.Coverage, path.Seed, path.Wander, path.WanderLength, path.Ends).Select(cell => (Column)cell),
        HouseProp house => house.Plan()?.Cells.Select(cell => (Column)cell) ?? [],
        TreeProp or RecipeProp => Standing(prop, DressingScope.BuiltOf(prop)),
        BoulderProp boulder => Standing(prop, BoulderRecipe.Build(new BoulderSettings(boulder.Style, boulder.Seed, default))),
        _ => [],
    };

    private static IEnumerable<Column> Standing(PlacedProp prop, Stamp built) => built.Footprint.Select(cell => (Column)((IPointPlacement)prop).ToFrame().ToMap(cell));
}
