using PgmStudio.Geom;

namespace PgmStudio.Domain;

/// <summary>
/// A PGM region, flat across all 17 types (discriminated by <see cref="Type"/>). Only the
/// fields relevant to a given type are populated; the serializer emits exactly the type's
/// field set, one per region type.
/// Coordinate fields are nullable: <c>null</c> models a template-variable component.
/// </summary>
public sealed class Region
{
    public string Id = "";
    public string Type = "unknown";
    /// <summary>The footprint the region spans, the parser's derived <c>bounds_2d</c>; null where none is known.</summary>
    public PgmRectangle? Bounds2d;

    // cuboid / rectangle (rectangle uses only the X/Z pair)
    public double? MinX, MinY, MinZ, MaxX, MaxY, MaxZ;
    // cylinder
    public double? BaseX, BaseY, BaseZ, Height;
    public double? Radius;            // cylinder / circle / sphere
    // circle
    public double? CenterX, CenterZ;
    // sphere / half / mirror origin
    public double? OriginX, OriginY, OriginZ;
    // block / point position
    public double? PosX, PosY, PosZ;
    // composites (union / negative / complement / intersect)
    public List<string>? Children;
    // transforms
    public string? SourceId;
    public double? NormalX, NormalY, NormalZ;   // half / mirror
    public double? OffsetX, OffsetY, OffsetZ;    // translate
    // reference
    public string? RefId;
    // above / below: PGM's half-spaces along each axis stated, intersected — above keeps what is at or past
    // a bound, below what is at or short of it
    public double? HalfX, HalfY, HalfZ;
}
