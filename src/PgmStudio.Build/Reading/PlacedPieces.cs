using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Boulders;
using PgmStudio.Criteria;
using System.Globalization;
using PgmStudio.Build.Lay;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Reading;

/// <summary>Reads the pieces of the layout into pieces, a copy for every side of the symmetry.</summary>
public static class PlacedPieces
{
    /// <summary>The pieces of every piece of one kind; a piece without an id takes its place in the list.</summary>
    public static IEnumerable<Piece> Of(ReadMap map, string word) =>
        map.Options.Pieces.SelectMany((placed, index) => PlacedPiece.PieceOf(placed) == word
            ? Copies(placed, new PieceId(word, placed.Id is { Length: > 0 } id ? id : index.ToString(CultureInfo.InvariantCulture), 0), map.Fold, map.Options.Lines)
                .Select(piece => placed is BlocksPiece { Room: { } room } ? piece with { Parent = RoomObjects.HouseOf(map, room, piece) } : piece)
            : []);

    /// <summary>One piece as a piece on every side of the symmetry.</summary>
    internal static IEnumerable<Piece> Copies(PlacedPiece placed, Fold fold) => Copies(placed, new PieceId(PlacedPiece.PieceOf(placed), "0", 0), fold, null);

    private static IEnumerable<Piece> Copies(PlacedPiece placed, PieceId id, Fold fold, IReadOnlyList<PlacementRuleJson>? lines)
    {
        var height = (placed as IPointPlacement)?.Height ?? Height.OnGround;
        var frame = FrameOf(placed);
        return Copies(placed, frame, fold).Select((image, copy) => new Piece(id.At(copy),
            new Placement(image, height, WritesOf(placed, lines)), Recipe: RecipeOf(placed), Settings: placed,
            Use: placed is BlocksPiece stated ? StatedRecipes.UseOf(stated.Kind) : null));
    }

    /// <summary>The frames a piece stands in on every side of the symmetry; one where it does not mirror.</summary>
    public static IEnumerable<Frame> Copies(PlacedPiece? placed, Frame frame, Fold fold) => placed is BlocksPiece { Mirrors: false } ? [frame] : fold.Images(frame);

    private static Frame FrameOf(PlacedPiece placed) => placed switch
    {
        IPointPlacement point => point.ToFrame(),
        HousePiece house when house.Plan() is { } plan => new Frame(plan.Bounds.Centre),
        FluidPiece fluid => fluid.ToFrame(),
        _ => default,
    };

    private static Column ColumnOf(double[] point) => Column.Holding(point[0], point[1]);

    /// <summary>How a piece lands: one that no line keeps off a fluid stands on its bed.</summary>
    public static Writes WritesOf(PlacedPiece placed, IReadOnlyList<PlacementRuleJson>? lines) => placed switch
    {
        TreePiece or BoulderPiece or ChestPiece or BlocksPiece when PlacedPiece.PieceOf(placed) is var kind && PlacedCriteria.PieceOverGround.Subject.Only!.Contains(kind) && kind != PieceKinds.House =>
            PlacementRules.For(kind, placed is BlocksPiece of ? StatedRecipes.UseOf(of.Kind) : null, placed.Id, RecipeOf(placed), lines).KeepsOffFluid(kind) ? Writes.Yield : Writes.Wade,
        ChestPiece or TreePiece or BlocksPiece or CloudPiece => Writes.Yield,
        _ => Writes.Replace,
    };

    /// <summary>The style a piece names, or null.</summary>
    public static string? RecipeOf(PlacedPiece placed) => placed switch
    {
        HousePiece house => Named(house.RecipeKey),
        BoulderPiece boulder => Named(boulder.RecipeKey),
        TreePiece tree => Named(tree.RecipeKey),
        BlocksPiece stated => Named(stated.RecipeKey),
        _ => null,
    };

    private static string? Named(string key) => key.Length > 0 ? key : null;

    /// <summary>The columns the pieces, paths and drawn pieces of some kinds cover, copies included.</summary>
    public static Columns Covered(string layoutJson, Fold fold, IReadOnlyList<string> kinds) => CoveredByPieces(layoutJson, fold, kinds).Union(CoveredByDrawn(layoutJson, kinds)).Union(CoveredByPaths(layoutJson, fold, kinds));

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

    private static Columns CoveredByPieces(string layoutJson, Fold fold, IReadOnlyList<string> kinds)
    {
        IReadOnlyList<PlacedPiece> placements;
        try { placements = DressingScope.PiecesOf(layoutJson); }
        catch (DressingParseException) { return Columns.Empty; }
        return Columns.Of(placements.Where(placed => kinds.Contains(PlacedPiece.PieceOf(placed))).SelectMany(placed =>
        {
            var drawn = CoveredBy(placed).ToList();
            var copies = new PieceCopies<PlacedPiece>(placed, [.. Copies(placed, fold)]);
            return copies.Carries.SelectMany(carry => drawn.Select(cell => (Column)carry.ToMap(cell)));
        }));
    }

    private static IEnumerable<Column> CoveredBy(PlacedPiece placed) => placed switch
    {
        HousePiece house => house.Plan()?.Cells.Select(cell => (Column)cell) ?? [],
        TreePiece or BlocksPiece => Standing(placed, DressingScope.BuiltOf(placed)),
        BoulderPiece boulder => Standing(placed, BoulderRecipe.Build(new BoulderSettings(boulder.Style, boulder.Seed, default))),
        _ => [],
    };

    private static IEnumerable<Column> Standing(PlacedPiece placed, Stamp built) => built.Footprint.Select(cell => (Column)((IPointPlacement)placed).ToFrame().ToMap(cell));
}
