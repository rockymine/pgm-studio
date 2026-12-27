using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Boulders;
using PgmStudio.Criteria;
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
            ? Copies(prop, new PieceId(word, prop.Id is { Length: > 0 } id ? id : index.ToString(CultureInfo.InvariantCulture), 0), map.Fold, map.Options.Lines)
                .Select(piece => prop is RecipeProp { Room: { } room } ? piece with { Parent = RoomObjects.HouseOf(map, room, piece) } : piece)
            : []);

    /// <summary>One prop as a piece on every side of the symmetry.</summary>
    internal static IEnumerable<Piece> Copies(PlacedProp prop, Fold fold) => Copies(prop, new PieceId(PlacedProp.PieceOf(prop), "0", 0), fold, null);

    private static IEnumerable<Piece> Copies(PlacedProp prop, PieceId id, Fold fold, IReadOnlyList<PlacementRuleJson>? lines)
    {
        var height = (prop as IPointPlacement)?.Height ?? Height.OnGround;
        var frame = FrameOf(prop);
        return Copies(prop, frame, fold).Select((image, copy) => new Piece(id.At(copy),
            new Placement(image, height, WritesOf(prop, lines)), Recipe: RecipeOf(prop), Settings: prop,
            Use: prop is RecipeProp stated ? StatedRecipes.UseOf(stated.Style.Label) : null));
    }

    /// <summary>The frames a thing stands in on every side of the symmetry; one where it does not mirror.</summary>
    public static IEnumerable<Frame> Copies(PlacedProp? prop, Frame frame, Fold fold) => prop is RecipeProp { Mirrors: false } ? [frame] : fold.Images(frame);

    private static Frame FrameOf(PlacedProp prop) => prop switch
    {
        IPointPlacement point => point.ToFrame(),
        HouseProp house when house.Plan() is { } plan => new Frame(plan.Bounds.Centre),
        FluidProp fluid => fluid.ToFrame(),
        FloraProp { Outline: { } outline } when OutlineReader.ShapeOf(outline) is { } drawn => new Frame(ColumnOf(drawn.Points[0])),
        _ => default,
    };

    private static Column ColumnOf(double[] point) => Column.Holding(point[0], point[1]);

    /// <summary>How a prop lands: one that no line keeps off a fluid stands on its bed.</summary>
    public static Writes WritesOf(PlacedProp prop, IReadOnlyList<PlacementRuleJson>? lines) => prop switch
    {
        TreeProp or BoulderProp or ChestProp or RecipeProp when PlacedProp.PieceOf(prop) is var kind && PropCriteria.PropOverGround.Subject.Only!.Contains(kind) && kind != PieceKinds.House =>
            PlacementRules.For(kind, prop is RecipeProp of ? StatedRecipes.UseOf(of.Style.Label) : null, prop.Id, RecipeOf(prop), lines).KeepsOffFluid(kind) ? Writes.Yield : Writes.Wade,
        ChestProp or TreeProp or RecipeProp or FloraProp or CloudProp => Writes.Yield,
        _ => Writes.Replace,
    };

    /// <summary>The style a prop names, or null.</summary>
    public static string? RecipeOf(PlacedProp prop) => prop switch
    {
        HouseProp house => Named(house.StyleKey),
        BoulderProp boulder => Named(boulder.StyleKey),
        TreeProp tree => Named(tree.StyleKey),
        RecipeProp stated => Named(stated.StyleKey),
        _ => null,
    };

    private static string? Named(string key) => key.Length > 0 ? key : null;

    /// <summary>The columns the props, paths and drawn pieces of some kinds cover, copies included.</summary>
    public static Columns Covered(string layoutJson, Fold fold, IReadOnlyList<string> kinds) => CoveredByProps(layoutJson, fold, kinds).Union(CoveredByDrawn(layoutJson, kinds)).Union(CoveredByPaths(layoutJson, fold, kinds));

    private static Columns CoveredByPaths(string layoutJson, Fold fold, IReadOnlyList<string> kinds)
    {
        if (!kinds.Contains(PieceKinds.Path)) return Columns.Empty;
        var drawn = PaintRuleReader.Of(SketchLayout.Stated(layoutJson)).Where(rule => rule.Label == PaintLabels.Path).SelectMany(rule => rule.Covered).ToList();
        return Columns.Of(drawn.Concat(fold.Copies.SelectMany(image => drawn.Select(cell => (Column)image.ToMap(cell)))));
    }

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
        HouseProp house => house.Plan()?.Cells.Select(cell => (Column)cell) ?? [],
        TreeProp or RecipeProp => Standing(prop, DressingScope.BuiltOf(prop)),
        BoulderProp boulder => Standing(prop, BoulderRecipe.Build(new BoulderSettings(boulder.Style, boulder.Seed, default))),
        _ => [],
    };

    private static IEnumerable<Column> Standing(PlacedProp prop, Stamp built) => built.Footprint.Select(cell => (Column)((IPointPlacement)prop).ToFrame().ToMap(cell));
}
