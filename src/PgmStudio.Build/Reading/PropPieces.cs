using System.Globalization;
using PgmStudio.Build.Dressing;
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
            : []);

    private static IEnumerable<Piece> Copies(PlacedProp prop, PieceId id, Fold fold)
    {
        var line = prop is StrokeProp { Points.Count: > 1 } stroke ? stroke.Line() : null;
        var height = (prop as IPointPlacement)?.Height ?? Height.OnGround;
        return fold.Images(FrameOf(prop, line)).Select((frame, copy) => new Piece(id.At(copy),
            new Placement(frame, height, WritesOf(prop)), Recipe: RecipeOf(prop),
            Shape: line is null ? null : Shape.Line([.. fold.ImageRing(line, copy).Select(ColumnOf)], ((StrokeProp)prop).Radius), Settings: prop));
    }

    private static Frame FrameOf(PlacedProp prop, List<double[]>? line) => prop switch
    {
        IPointPlacement point => point.ToFrame(),
        HouseProp house when house.Plan() is { } plan => new Frame(plan.Bounds.Centre),
        StrokeProp when line is not null => new Frame(ColumnOf(line[0])),
        FluidProp { Points.Count: > 0 } fluid => new Frame(ColumnOf(fluid.Points[0])),
        FloraProp { Points.Count: > 0 } flora => new Frame(ColumnOf(flora.Points[0])),
        _ => default,
    };

    private static Column ColumnOf(double[] point) => Column.Holding(point[0], point[1]);

    private static Writes WritesOf(PlacedProp prop) => prop switch
    {
        BoulderProp or RecipeProp { Style.Label: PieceKinds.Boulder } => Writes.Wade,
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
}
