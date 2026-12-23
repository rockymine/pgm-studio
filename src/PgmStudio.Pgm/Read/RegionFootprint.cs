using PgmStudio.Geom;
using PgmStudio.Pgm.Editing;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm;

using Dict = Dictionary<string, object?>;

/// <summary>The columns a region of the map document covers whatever the height, each tested at its centre as PGM tests a block.</summary>
public static class RegionFootprint
{
    // PGM refuses a region that holds itself; a document edited by hand may still state one.
    private const int MostNested = 32;

    /// <summary>The columns of <paramref name="over"/> a region covers, or null where it bounds no column.</summary>
    public static Columns? Of(object? reference, Dict regions, ColumnRect over) =>
        Test(reference, regions) is { } holds
            ? Columns.Where(over, column => column.Centre is var centre && holds(centre[0], centre[1]))
            : null;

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
            case "circle": return Disc(region, "center", edge: true);
            case "sphere": return Disc(region, "origin", edge: true);
            case "cylinder": return Disc(region, "base", edge: false);
            case "block":
            {
                var column = Column.Holding(At(region, "position", "x"), At(region, "position", "z"));
                return (x, z) => Column.Holding(x, z) == column;
            }
            case "point":
            {
                double atX = At(region, "position", "x"), atZ = At(region, "position", "z");
                return (x, z) => x == atX && z == atZ;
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
                double normalX = At(region, "normal", "x"), normalZ = At(region, "normal", "z");
                double originX = At(region, "origin", "x"), originZ = At(region, "origin", "z");
                return (x, z) => Reflection.Point(x, z, normalX, normalZ, originX, originZ) is var image && source(image.X, image.Z);
            }
            case "translate":
            {
                if (Inner(region.GetValueOrDefault("source_id")) is not { } source) return null;
                var by = new Vec3(At(region, "offset", "x"), 0, At(region, "offset", "z"));
                return (x, z) => new Vec3(x, 0, z) - by is var before && source(before.X, before.Z);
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
    private static Func<double, double, bool>? Disc(Dict region, string centre, bool edge)
    {
        if (Number(region, "radius") is not { } radius) return null;
        var middle = new Vec3(At(region, centre, "x"), 0, At(region, centre, "z"));
        return (x, z) => new Vec3(x, 0, z) - middle is var reach && reach.Dot(reach) is var squared
                         && (edge ? squared <= radius * radius : squared < radius * radius);
    }

    private static Func<double, double, bool>? Half(double originX, double originZ, double normalX, double normalZ) =>
        normalX == 0 && normalZ == 0 ? null : (x, z) => new Vec3(normalX, 0, normalZ).Dot(new Vec3(x, 0, z) - new Vec3(originX, 0, originZ)) >= 0;

    /// <summary>The finite bounds an entry states under <c>min</c> and <c>max</c>, or null.</summary>
    /// <param name="stated">The entry.</param>
    internal static Rectangle? Bounds(Dict stated) =>
        Corners(stated) is { } rect && double.IsFinite(rect.Width) && double.IsFinite(rect.Depth) ? rect : null;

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
