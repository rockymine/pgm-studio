using PgmStudio.Geom;
using PgmStudio.Pgm.Editing;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm;

using Dict = Dictionary<string, object?>;

/// <summary>What a region of the map document covers, each column tested at its centre as PGM tests a block.</summary>
public static class RegionFootprint
{
    // PGM refuses a region that holds itself; a document edited by hand may still state one.
    private const int MostNested = 32;

    private const int Slack = 1;

    // Bukkit's Vector.equals, which PGM compares a point region with.
    private const double SamePoint = 0.000001;

    /// <summary>The columns of <paramref name="over"/> a region covers, or null where it bounds no column.</summary>
    public static Columns? Of(object? reference, Dict regions, ColumnRect over) => Of(reference, regions, over, 0);

    private static Columns? Of(object? reference, Dict regions, ColumnRect over, int depth)
    {
        if (depth <= MostNested && Entry(reference, regions) is { } region && Word(region) == "union")
        {
            var parts = Children(region).Select(child => Of(child, regions, over, depth + 1)).OfType<Columns>().ToList();
            return parts.Count == 0 ? null : parts.Aggregate((all, part) => all.Union(part));
        }
        return Test(reference, regions, depth) is { } holds
            ? Columns.Where(Within(over, Reach(reference, regions, depth)), column => column.Centre is var centre && holds(centre[0], centre[1]))
            : null;
    }

    private static ColumnRect Within(ColumnRect over, Rectangle? reach)
    {
        if (reach is not { } round) return over;
        var (minX, minZ, maxX, maxZ) = round.Grown(Slack);
        var held = new Rectangle(Math.Max(over.MinX, minX), Math.Max(over.MinZ, minZ), Math.Min(over.MaxX, maxX), Math.Min(over.MaxZ, maxZ));
        return held.IsEmpty ? default : RegionSpan.Blocks(held);
    }

    private static Rectangle? Reach(object? reference, Dict regions, int depth = 0)
    {
        if (depth > MostNested || Entry(reference, regions) is not { } region) return null;
        Rectangle? Inner(object? inner) => Reach(inner, regions, depth + 1);
        Rectangle? About(string centre) => Number(region, "radius") is { } radius
            ? new Rectangle(At(region, centre, "x"), At(region, centre, "z"), At(region, centre, "x"), At(region, centre, "z")).Grown(Math.Abs(radius))
            : null;
        switch (Word(region))
        {
            case "rectangle" or "cuboid": return Corners(region) ?? Corners(DocAccess.DictOf(region, "bounds_2d"));
            case "block" or "point": return new Rectangle(At(region, "position", "x"), At(region, "position", "z"), At(region, "position", "x"), At(region, "position", "z"));
            case "circle": return About("center");
            case "sphere": return About("origin");
            case "cylinder": return About("base");
            case "union":
            {
                var children = Children(region).Select(Inner).ToList();
                return children.Count > 0 && children.All(child => child is not null) ? Rectangle.Around(children.OfType<Rectangle>()) : null;
            }
            case "complement": return Children(region) is [var whole, ..] ? Inner(whole) : null;
            case "intersect": return Children(region).Select(Inner).FirstOrDefault(child => child is not null);
            case "mirror":
                return Inner(region.GetValueOrDefault("source_id")) is { } source
                    ? RegionBoundsDeriver.Mirror(source, At(region, "normal", "x"), At(region, "normal", "z"), At(region, "origin", "x"), At(region, "origin", "z"))
                    : null;
            case "translate": return Inner(region.GetValueOrDefault("source_id"))?.Shifted(At(region, "offset", "x"), At(region, "offset", "z"));
            case "reference": return Inner(region.GetValueOrDefault("ref_id"));
            default: return null;
        }
    }

    /// <summary>The regions of <paramref name="doc"/>, read as they stand when asked.</summary>
    public static IRegionReader ReaderOf(Dict doc) => new DocumentRegions(doc);

    private sealed class DocumentRegions(Dict doc) : IRegionReader
    {
        private Dict Regions => DocAccess.DictOf(doc, "regions");

        public Columns? Covered(object? reference, ColumnRect over) => Of(reference, Regions, over);

        public (double Low, double High) Heights(object? reference) => RegionFootprint.Heights(reference, Regions);

        public Column? Middle(object? reference, ColumnRect over) => RegionFootprint.Middle(reference, Regions, over);

        public int? LowestCourse(object? reference) => RegionFootprint.LowestCourse(reference, Regions);
    }

    private static Column? Middle(object? reference, Dict regions, ColumnRect over)
    {
        if (Entry(reference, regions) is not { } region) return null;
        var bounds = Bounds(DocAccess.DictOf(region, "bounds_2d")) ?? Bounds(region);
        var frame = bounds is { } around && !Unbounded(region, regions) ? RegionSpan.Blocks(around) : over;
        if (Of(region, regions, frame) is { IsEmpty: false } held)
            return held.Middle is var middle && held.Contains(middle) ? middle : held.MinBy(column => column.DistanceTo(middle));
        if (Word(region) is "point" or "block") return Column.Holding(At(region, "position", "x"), At(region, "position", "z"));
        return bounds is { } stated ? Column.Holding(stated.Centre.X, stated.Centre.Z) : null;
    }

    private static int? LowestCourse(object? reference, Dict regions, int depth = 0)
    {
        if (depth > MostNested || Entry(reference, regions) is not { } region) return null;
        double? height = Word(region) switch
        {
            "cuboid" => Heights(region, regions).Low,
            "cylinder" => Number(region.GetValueOrDefault("base"), "y"),
            "sphere" or "half" => Number(region.GetValueOrDefault("origin"), "y"),
            "block" or "point" => Number(region.GetValueOrDefault("position"), "y"),
            "mirror" => LowestCourse(region.GetValueOrDefault("source_id"), regions, depth + 1),
            "translate" => LowestCourse(region.GetValueOrDefault("source_id"), regions, depth + 1) + At(region, "offset", "y"),
            "reference" => LowestCourse(region.GetValueOrDefault("ref_id"), regions, depth + 1),
            _ => null,
        };
        return height is { } at && double.IsFinite(at) ? Column.AxisHolding(at) : null;
    }

    private static (double Low, double High) Heights(object? reference, Dict regions, int depth = 0)
    {
        var all = (double.NegativeInfinity, double.PositiveInfinity);
        if (depth > MostNested || Entry(reference, regions) is not { } region) return all;
        var children = Children(region);
        switch (Word(region))
        {
            case "cuboid" when Number(region.GetValueOrDefault("min"), "y") is { } low && Number(region.GetValueOrDefault("max"), "y") is { } high:
                return (Math.Min(low, high), Math.Max(low, high));
            case "cylinder" when Number(region.GetValueOrDefault("base"), "y") is { } bottom:
                return (bottom, bottom + (Number(region, "height") ?? double.PositiveInfinity));
            case "sphere" when Number(region.GetValueOrDefault("origin"), "y") is { } middle && Number(region, "radius") is { } radius:
                return (middle - radius, middle + radius);
            case "above" when Number(region, "y") is { } floor:
                return (floor, double.PositiveInfinity);
            case "below" when Number(region, "y") is { } ceiling:
                return (double.NegativeInfinity, ceiling);
            case "union" when children.Count > 0:
            {
                var spans = children.Select(child => Heights(child, regions, depth + 1)).ToList();
                return (spans.Min(span => span.Low), spans.Max(span => span.High));
            }
            case "intersect" when children.Count > 0:
            {
                var spans = children.Select(child => Heights(child, regions, depth + 1)).ToList();
                return (spans.Max(span => span.Low), spans.Min(span => span.High));
            }
            case "mirror":
                return Heights(region.GetValueOrDefault("source_id"), regions, depth + 1);
            case "translate":
            {
                var (low, high) = Heights(region.GetValueOrDefault("source_id"), regions, depth + 1);
                var lift = At(region, "offset", "y");
                return (low + lift, high + lift);
            }
            case "reference":
                return Heights(region.GetValueOrDefault("ref_id"), regions, depth + 1);
            default:
                return all;
        }
    }

    /// <summary>Whether a region, stated by id or inline, covers every column but some area.</summary>
    public static bool Unbounded(object? reference, Dict regions) => Unbounded(reference, regions, 0);

    private static bool Unbounded(object? reference, Dict regions, int depth)
    {
        if (depth > MostNested || Entry(reference, regions) is not { } region) return false;
        var children = Children(region);
        return Word(region) switch
        {
            "negative" or "everywhere" => true,
            "complement" => children.Count > 0 && Unbounded(children[0], regions, depth + 1),
            "union" => children.Any(child => Unbounded(child, regions, depth + 1)),
            _ => false,
        };
    }

    private static Func<double, double, bool>? Test(object? reference, Dict regions, int depth = 0)
    {
        if (depth > MostNested || Entry(reference, regions) is not { } region) return null;
        Func<double, double, bool>? Inner(object? inner) => Test(inner, regions, depth + 1);
        switch (Word(region))
        {
            case "rectangle" or "cuboid":
                return (Corners(region) ?? Corners(DocAccess.DictOf(region, "bounds_2d"))) is { } rect ? rect.Covers : null;
            case "circle": return Round(region, "center", edge: true);
            case "sphere": return Round(region, "origin", edge: true);
            case "cylinder": return Round(region, "base", edge: false);
            case "block":
            {
                var column = Column.Holding(At(region, "position", "x"), At(region, "position", "z"));
                return (x, z) => Column.Holding(x, z) == column;
            }
            case "point":
            {
                double atX = At(region, "position", "x"), atZ = At(region, "position", "z");
                return (x, z) => Math.Abs(x - atX) < SamePoint && Math.Abs(z - atZ) < SamePoint;
            }
            case "half":
                return Half(At(region, "origin", "x"), At(region, "origin", "z"), At(region, "normal", "x"), At(region, "normal", "z"));
            case "above" or "below":
            {
                var way = Word(region) == "above" ? 1.0 : -1.0;
                return All([
                    Number(region, "x") is { } atX ? Half(atX, 0, way, 0) : null,
                    Number(region, "z") is { } atZ ? Half(0, atZ, 0, way) : null,
                ]);
            }
            case "everywhere": return (_, _) => true;
            case "nowhere": return (_, _) => false;
            case "union": return Any(Children(region).Select(Inner));
            case "intersect": return All(Children(region).Select(Inner));
            case "negative": return Any(Children(region).Select(Inner)) is { } held ? (x, z) => !held(x, z) : (_, _) => true;
            case "complement":
            {
                var children = Children(region);
                if (children.Count == 0 || Inner(children[0]) is not { } whole) return null;
                return Any(children.Skip(1).Select(Inner)) is { } cut ? (x, z) => whole(x, z) && !cut(x, z) : whole;
            }
            case "mirror":
            {
                if (Inner(region.GetValueOrDefault("source_id")) is not { } source) return null;
                var plane = new HalfPlane(At(region, "origin", "x"), At(region, "origin", "z"), At(region, "normal", "x"), At(region, "normal", "z"));
                if (plane is { NormalX: 0, NormalZ: 0 }) return source;
                return (x, z) => plane.Image(x, z) is var image && source(image.X, image.Z);
            }
            case "translate":
            {
                if (Inner(region.GetValueOrDefault("source_id")) is not { } source) return null;
                var move = new Translation(At(region, "offset", "x"), At(region, "offset", "z"));
                return (x, z) => move.Source(x, z) is var from && source(from.X, from.Z);
            }
            case "reference": return Inner(region.GetValueOrDefault("ref_id"));
            default: return null;
        }
    }

    private static Func<double, double, bool>? Any(IEnumerable<Func<double, double, bool>?> tests)
    {
        var stated = tests.OfType<Func<double, double, bool>>().ToArray();
        return stated.Length == 0 ? null : (x, z) => stated.Any(test => test(x, z));
    }

    private static Func<double, double, bool>? All(IEnumerable<Func<double, double, bool>?> tests)
    {
        var stated = tests.OfType<Func<double, double, bool>>().ToArray();
        return stated.Length == 0 ? null : (x, z) => stated.All(test => test(x, z));
    }

    // PGM counts a point on the rim in for a circle and a sphere, and out for a cylinder.
    private static Func<double, double, bool>? Round(Dict region, string centre, bool edge)
    {
        if (Number(region, "radius") is not { } radius) return null;
        return new Disc(At(region, centre, "x"), At(region, centre, "z"), radius, edge).HoldsPoint;
    }

    private static Func<double, double, bool>? Half(double originX, double originZ, double normalX, double normalZ) =>
        normalX == 0 && normalZ == 0 ? null : new HalfPlane(originX, originZ, normalX, normalZ).HoldsPoint;

    /// <summary>The finite bounds an entry states under <c>min</c> and <c>max</c>, or null.</summary>
    /// <param name="stated">The entry.</param>
    internal static Rectangle? Bounds(Dict stated) =>
        Corners(stated) is { } rect && new[] { rect.MinX, rect.MinZ, rect.MaxX, rect.MaxZ }.All(double.IsFinite) ? rect : null;

    private static Rectangle? Corners(Dict stated) =>
        Number(stated.GetValueOrDefault("min"), "x") is { } x1 && Number(stated.GetValueOrDefault("min"), "z") is { } z1
        && Number(stated.GetValueOrDefault("max"), "x") is { } x2 && Number(stated.GetValueOrDefault("max"), "z") is { } z2
            ? Rectangle.Spanning(x1, z1, x2, z2) : null;

    // A region reference as its document entry, PGM's built-in everywhere and nowhere included.
    private static Dict? Entry(object? reference, Dict regions) => reference as Dict
        ?? (reference is string id
            ? regions.GetValueOrDefault(id) as Dict ?? (id is "everywhere" or "nowhere" ? new Dict { ["type"] = id } : null)
            : null);

    private static string? Word(Dict region) => region.GetValueOrDefault("type") as string;

    private static List<object?> Children(Dict region) => DocAccess.ListOf(region, "children");

    private static double At(Dict region, string point, string axis) => Number(region.GetValueOrDefault(point), axis) ?? 0;

    private static double? Number(object? entry, string field) =>
        (entry as Dict)?.GetValueOrDefault(field) is { } stated ? Coord.Decode(stated) : null;
}
