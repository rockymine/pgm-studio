using PgmStudio.Geom;

namespace PgmStudio.Client.Features.Configure;

/// <summary>The shapes a Configure step hands the world canvas to draw (<see cref="WorldCanvas.SetAuthorRegionsAsync"/>).</summary>
internal static class CanvasShapes
{
    /// <summary>A dot one block across round a point; <paramref name="primary"/> draws it brighter.</summary>
    public static object Marker(string id, double x, double z, string color, string label, bool primary) => new
    {
        id, type = "point", marker = true, primary, color, label,
        bounds = Bounds(new Rectangle(x, z, x, z).Grown(0.5)),
    };

    /// <summary>A rectangle; a <paramref name="ghost"/> is a copy the canvas neither picks nor resizes.</summary>
    public static object Zone(string id, Rectangle rect, string color, string label, bool ghost) => new
    {
        id, type = "rectangle", ghost, color, label, bounds = Bounds(rect),
    };

    /// <summary>The footprint of a block volume.</summary>
    public static object Volume(string id, BlockCuboid volume, string color, string label, bool primary) => new
    {
        id, type = "cuboid", primary, color, label, bounds = Bounds(volume.Footprint),
    };

    /// <summary>The bounds of a shape under the names the canvas reads.</summary>
    public static object Bounds(Rectangle rect) => new { min_x = rect.MinX, min_z = rect.MinZ, max_x = rect.MaxX, max_z = rect.MaxZ };

    /// <summary>The place in a list a picked shape's id names, for ids made of <paramref name="prefix"/> and that place.</summary>
    public static int? PlaceOf(string? id, string prefix, int count) =>
        id is not null && id.StartsWith(prefix) && int.TryParse(id[prefix.Length..], out var at) && at < count ? at : null;
}
