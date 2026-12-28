using PgmStudio.Build.Masks;
using PgmStudio.Build.Place;
using PgmStudio.Build;
using PgmStudio.Build.Builder;
using PgmStudio.Build.Brushes;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using PgmStudio.Build.Lay;
using System.Text.Json.Nodes;
using PgmStudio.Contracts;
using PgmStudio.Intent;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft;
using PgmStudio.Build.Reading;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Paint;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Api.Services;

/// <summary>Places a piece on a sample patch: as it stands, and as the cards of a picker.</summary>
public static class DressingPreview
{
    private const int Span = 56;          // blocks across the sample
    private const int GroundTop = 8;      // the sample's first air course
    private const int SkyCourses = 40;    // how far above the ground anything could reach
    private const int GroundShown = 3;    // courses of ground under the pieces, so they read as seated on it

    private const int GroundFrom = GroundTop - GroundShown;

    /// <summary>How far in from the sample's border the ground begins. The painter reads a footprint's
    /// perimeter as its edge and finishes it as one — a rim course over a wall — so the outermost ring of the
    /// patch is the sample's own boundary rather than ground a piece could stand on. Both views look inside it:
    /// from above it framed every picture in rim, and from the side it was the entire front face, walling off
    /// the grass the piece is actually planted in.</summary>
    private const int Edge = 1;

    /// <summary>A placed piece with the ground about it, and the box round both.</summary>
    public static (VoxelWorld World, BlockCuboid Box) Standing(PlacedPiece piece, ThemePaint theme)
    {
        var span = SpanFor(piece);
        var (world, _, ground) = Dressed([Centred(piece, span / 2, span / 2)], theme, span);

        var maxY = GroundTop;
        var stood = new HashSet<Column>();
        foreach (var column in ground.Cells())
        {
            if (BlockRead.Top(world, column.X, column.Z, GroundTop + SkyCourses - 1) is not { At.Y: >= GroundTop and var top }) continue;
            stood.Add(column);
            maxY = Math.Max(maxY, top);
        }

        var extent = ColumnRect.Around(stood.Count == 0 ? [(span / 2, span / 2)] : stood);
        return (world, extent.Grown(StandingRing).Intersect(ground)!.Value.Box(GroundFrom, maxY));
    }

    /// <summary>The theme a piece is shown on: one course of grass over dirt.</summary>
    public const string GrassTheme = """
        {"paint": [{"id": "fill", "material": {"kind": "solid", "id": 3}},
                   {"id": "surface", "material": {"kind": "solid", "id": 2}, "masks": [{"kind": "depth", "to": 1}]}]}
        """;

    /// <summary>The paint of <see cref="GrassTheme"/>.</summary>
    public static ThemePaint GrassGround { get; } = PaintRuleReader.PaintOf(TerrainThemeJson.Deserialize(GrassTheme), ThemePaint.Plain);

    /// <summary>Blocks of ground drawn round a piece's own extent, so it reads as standing on something.</summary>
    private const int StandingRing = 2;

    /// <summary>The boulder forms as picker cards, each an actual rock, under the names the library's seeded
    /// boulders carry.</summary>
    public static IReadOnlyList<PieceOptionDto> BoulderFormCards(BoulderPiece template, PictureSprites sprites)
        => [.. Enum.GetValues<BoulderForm>().Select(form => Card(form.ToString().ToLowerInvariant(), BoulderFormLabels[form],
            template with { Style = template.Style with { Form = form } }, sprites, null))];

    /// <summary>Every vanilla species as a picker card, with the proportions it was drawn at.</summary>
    public static IReadOnlyList<PieceOptionDto> SpeciesCards(PictureSprites sprites)
        => [.. PlantPalette.Species.Select(species => Card(species.Name, species.Name,
            new TreePiece { Seed = 5, Style = new TreeStyle { Species = species.Name, Height = species.Height } }, sprites,
            new JsonObject { ["species"] = species.Name, ["height"] = species.Height }.ToJsonString()))];

    private static PieceOptionDto Card(string key, string label, PlacedPiece piece, PictureSprites sprites, string? defaults)
        => new(key, label, StructureCard.Stage("piece-option", $"{key}\n{defaults}\n{DressingJson.SerializePiece(piece)}\n{Told(piece)}", sprites,
            () => Standing(piece, GrassGround), scale: 1), defaults);

    private static string? Told(PlacedPiece piece) => piece switch
    {
        TreePiece tree => DressingJson.SerializeStyle(tree.Style),
        BoulderPiece boulder => DressingJson.SerializeStyle(boulder.Style),
        _ => null,
    };

    private static readonly IReadOnlyDictionary<BoulderForm, string> BoulderFormLabels = new Dictionary<BoulderForm, string>
    {
        [BoulderForm.Round] = "Erratic",
        [BoulderForm.Outcrop] = "Outcrop", [BoulderForm.Cairn] = "Cairn",
    };

    /// <summary>How wide a sample a piece needs to read: enough ground around a marker to see its shape and its
    /// footing, and enough of an area to see its density field do anything.
    ///
    /// <para>Sized from the piece's <em>bounded</em> reach rather than its raw field. The patch is built column
    /// by column and then painted, so its cost is quadratic in this number: a height that arrived out of range
    /// would cut a sample a thousand blocks across, which is a preview that never returns rather than an odd
    /// picture. Every other reader of these knobs bounds them, and the sample has to agree or the bound is
    /// only half applied.</para></summary>
    private static int SpanFor(PlacedPiece piece) => piece switch
    {
        TreePiece tree => Math.Max(24, (int)tree.Style.Reach + 8),
        BlocksPiece stated => Math.Max(24, Math.Clamp(stated.Recipe.Courses, 5, 40) + 8),
        BoulderPiece boulder => Math.Max(16, (int)(boulder.Style.Reach * 5)),
        _ => Span,
    };

    /// <summary>The piece moved so its own middle sits at (<paramref name="x"/>, <paramref name="z"/>) — a card
    /// shows the piece, not the corner of the map it was placed in — and onto the sample's one ground, which has
    /// none of the storeys a placed piece may name.</summary>
    private static PlacedPiece Centred(PlacedPiece piece, int x, int z) => (piece switch
    {
        TreePiece tree => tree with { X = x, Z = z },
        BoulderPiece boulder => boulder with { X = x, Z = z },
        BlocksPiece stated => stated with { X = x, Z = z },
        FluidPiece { Outline: { } outline } fluid => fluid with { Outline = Recentre(outline, x, z) },
        HousePiece house => house with { Wings = RecentreWings(house.Wings, x, z) },
        _ => piece,
    }) with { Layer = null };

    private static StatedOutline Recentre(StatedOutline outline, int x, int z)
    {
        if (OutlineReader.ShapeOf(outline) is not { } drawn) return outline;
        var move = Centring(drawn.Outline.Count > 0 ? drawn.Outline : drawn.Points, x, z);
        double[]? At(double?[]? point) => point is [{ } atX, { } atZ, ..] ? Moved([atX, atZ], move) : null;
        double[]? Handle(double[]? point) => point is null ? null : Moved(point, move);
        var (low, high, centre) = (At([outline.MinX, outline.MinZ]), At([outline.MaxX, outline.MaxZ]), At([outline.CenterX, outline.CenterZ]));
        return new StatedOutline
        {
            Type = outline.Type, Radius = outline.Radius, RadiusZ = outline.RadiusZ, Turn = outline.Turn, Ends = outline.Ends, Rough = outline.Rough,
            MinX = low?[0], MinZ = low?[1], MaxX = high?[0], MaxZ = high?[1], CenterX = centre?[0], CenterZ = centre?[1],
            Vertices = outline.Vertices is null ? null : [.. outline.Vertices.Select(point => Moved(point, move))],
            Controls = outline.Controls?.ToDictionary(handle => handle.Key, handle => new OutlineControl { In = Handle(handle.Value.In), Out = Handle(handle.Value.Out) }),
        };
    }

    private static Vec3 Centring(IEnumerable<double[]> points, int x, int z)
    {
        var middle = Rectangle.Around(points.Select(point => (point[0], point[1]))).Centre;
        return new Vec3(x, 0, z) - new Vec3(middle.X, 0, middle.Z);
    }

    private static double[] Moved(double[] point, Vec3 move)
    {
        var (x, z) = move.Moves(point[0], point[1]);
        return [x, z];
    }

    /// <summary>The same recentring, over every wing at once: the delta is measured across all of them so a
    /// multi-wing building keeps its own shape, and then every wing's own two corners are carried by it. What
    /// each wing <em>states</em> is untouched — moving a building does not reroof it.</summary>
    private static List<AuthoredWing> RecentreWings(IReadOnlyList<AuthoredWing> wings, int x, int z)
    {
        if (wings.Count == 0) return [];
        var move = Centring(wings.SelectMany(wing => wing.Corners), x, z);
        return [.. wings.Select(wing => wing with
        {
            Corners = [.. wing.Corners.Select(point => Moved(point, move))],
        })];
    }

    private static (VoxelWorld World, DressingPlacement Placed, ColumnRect Ground) Dressed(
        IReadOnlyList<PlacedPiece> pieces, ThemePaint theme, int span = Span)
    {
        var world = new VoxelWorld();
        var patch = ColumnRect.FromSize(0, 0, span, span);
        var surface = patch.Cells().ToDictionary(column => column, _ => GroundTop);

        var record = new WorldProvenance();
        PreviewGround.Lay(world, record, surface, _ => Blocks.Stone);
        TerrainPainter.Paint(world, record, surface, theme);
        return (world, Decorator.Decorate(Decorator.Site(world, surface, pieces, record: record)), patch.Grown(-Edge));
    }
}
