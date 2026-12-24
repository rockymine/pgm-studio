using System.Text.Json.Serialization;
using PgmStudio.Geom.Relief;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Client.Features.Sketch;

// The sketch layout the JS bridge (sketch-bridge.js OnLayout) pushes to the panel — compact:
// render fields + a precomputed dim label, keyed in the bridge's camelCase.

public sealed record SketchShapeRow(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("operation")] string Operation,
    [property: JsonPropertyName("override")] bool Override,
    [property: JsonPropertyName("dim")] string Dim,
    [property: JsonPropertyName("height")] double Height = 1,   // a shape is never zero-height
    [property: JsonPropertyName("floor")] double Floor = 0,
    // How the top is decided against the ground it stands on. Empty is ordinary ground; level / raise / sink /
    // drape make the shape something standing IN the terrain rather than being it, which the modifiers leave out.
    [property: JsonPropertyName("heightMode")] string HeightMode = "",
    // How far in from its outline an erected shape eases into the ground it meets. Zero is a sheer face.
    [property: JsonPropertyName("skirt")] double Skirt = 0,
    // Whether the modifiers leave the shape's ground out: `hold` keeps it at its own height, empty lets them
    // reshape it.
    [property: JsonPropertyName("reliefScope")] string ReliefScope = "",
    // A path's band: half-width, how its edges are drawn, and the seed a rough edge wanders by. Empty on
    // every other kind of shape, which is what the inspector reads to know whether to offer them.
    [property: JsonPropertyName("radius")] double Radius = 0,
    [property: JsonPropertyName("strokeEdge")] string StrokeEdge = "",
    [property: JsonPropertyName("strokeSeed")] int StrokeSeed = 0,
    [property: JsonPropertyName("turn")] double Turn = 0,
    [property: JsonPropertyName("tilt")] double Tilt = 0,
    [property: JsonPropertyName("sunk")] double Sunk = 0)
{
    /// <summary>Whether the shape is a solid standing in the block grid rather than ground drawn by outline.</summary>
    public bool IsSolid => ShapeKinds.Solids.Contains(Type);

    /// <summary>The kind of outline the shape is drawn with: a solid's footprint, or its own kind.</summary>
    public string Footprint => ShapeKinds.Footprint(Type);

    /// <summary>The name a shape of its kind is shown under, in the inspector and its group's list.</summary>
    public string Name => Type switch
    {
        ShapeKinds.Rectangle => "Rectangle",
        ShapeKinds.Circle    => "Circle",
        ShapeKinds.Polygon   => "Polygon",
        ShapeKinds.Lasso     => "Lasso",
        ShapeKinds.Polyline  => "Polyline",
        ShapeKinds.Box       => "Box",
        ShapeKinds.Cylinder  => "Cylinder",
        ShapeKinds.Sphere    => "Sphere",
        _                    => "Shape",
    };

    /// <summary>The glyph a list draws beside the shape.</summary>
    public string Icon => Type switch
    {
        ShapeKinds.Rectangle => "rectangle-horizontal",
        ShapeKinds.Circle    => "circle",
        ShapeKinds.Polygon   => "pentagon",
        ShapeKinds.Lasso     => "lasso",
        ShapeKinds.Polyline  => "spline",
        ShapeKinds.Box       => "box",
        ShapeKinds.Cylinder  => "cylinder",
        ShapeKinds.Sphere    => "globe",
        _                    => "square",
    };
}

/// <summary>The plan piece a click picked (sketch-bridge.js <c>OnStructuralSelected</c>): a spawn or wool
/// room's region, or the building footprint inside one. It is not one of <see cref="SketchShapeRow"/> — the
/// bridge keeps the plan's pieces apart from the shapes an author drew — so the row carries what it states
/// rather than an id to look up.
///
/// <para><see cref="HeightAuthored"/> says the region's <see cref="Height"/> is a number the author
/// corrected rather than the one the layout was written with. A <c>building</c> carries no height of its own —
/// the region it stands in is what its ground is — so its fields read empty.</para>
///
/// <para><see cref="Carried"/> says the piece is a symmetry copy rather than the one authored: it is drawn and
/// listed, and never picked.</para>
/// </summary>
public sealed record SketchStructuralRow(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("role")] string Role,
    [property: JsonPropertyName("color")] string? Color,
    [property: JsonPropertyName("piece")] bool Piece,
    [property: JsonPropertyName("height")] double? Height,
    [property: JsonPropertyName("heightAuthored")] bool HeightAuthored,
    [property: JsonPropertyName("minX")] double MinX,
    [property: JsonPropertyName("minZ")] double MinZ,
    [property: JsonPropertyName("maxX")] double MaxX,
    [property: JsonPropertyName("maxZ")] double MaxZ,
    [property: JsonPropertyName("carried")] bool Carried = false)
{
    /// <summary>Whether this piece is a region — the shape that carries a height — as against the building
    /// footprint drawn inside one or a play piece that is not a room.</summary>
    public bool IsRegion => !Piece && Role != StructuralRoles.Building;

    /// <summary>Whether the piece turns: a room, its building, a build area, a water lane and a defence chest.</summary>
    public bool Turns => !Piece || Role is PieceKinds.BuildArea or PieceKinds.WaterLane or PieceKinds.Chest;

    /// <summary>Whether the piece is a room's point, which moves, comes and goes with its room.</summary>
    public bool IsPoint => Role is PieceKinds.SpawnPoint or PieceKinds.WoolSpawn;

    /// <summary>The ground the piece covers.</summary>
    [JsonIgnore]
    public Rectangle Bounds => new(MinX, MinZ, MaxX, MaxZ);

    /// <summary>The point at the middle of the piece, in blocks.</summary>
    public (double X, double Z) Middle => Bounds.Centre;

    /// <summary>The piece's extent in blocks, the way every other selection on this canvas reads one.</summary>
    public string Dim => $"{Bounds.Width:0.#} × {Bounds.Depth:0.#}";

    /// <summary>Who it belongs to: a spawn's team colour, a wool's dye.</summary>
    public string Who => Color ?? "";

    /// <summary>The icon a piece of its kind is shown under, in the inspector and the Layout list.</summary>
    public string Icon => IconFor(Role);

    /// <summary>The icon a piece of <paramref name="role"/> is shown under, wherever it is offered or listed.</summary>
    public static string IconFor(string role) => role switch
    {
        PieceKinds.Destroyable => "gem",
        PieceKinds.Core => "flame",
        PieceKinds.ControlPoint => "flag",
        PieceKinds.IronCube => "pickaxe",
        PieceKinds.Wall => "brick-wall",
        PieceKinds.Chest => "box",
        PieceKinds.Observer => "eye",
        PieceKinds.SpawnPoint or PieceKinds.WoolSpawn => "crosshair",
        StructuralRoles.Building => "house",
        _ => "square-dashed",
    };

    /// <summary>The name a piece of its kind is shown under, in the inspector and the Layout list.</summary>
    public string Label => Role switch
    {
        StructuralRoles.Spawn => "Spawn room",
        StructuralRoles.WoolRoom => "Wool room",
        StructuralRoles.Building => "Building",
        PieceKinds.Destroyable => "Monument",
        PieceKinds.Core => "Core",
        PieceKinds.ControlPoint => "Capture point",
        PieceKinds.BuildArea => "Build region",
        PieceKinds.WaterLane => "Water lane",
        PieceKinds.IronCube => "Iron cube",
        PieceKinds.Wall => "Wall",
        PieceKinds.Chest => "Defence chest",
        PieceKinds.Observer => "Observer",
        PieceKinds.SpawnPoint => "Spawn",
        PieceKinds.WoolSpawn => "Wool spawn",
        _ => Role,
    };
}

public sealed record SketchGroupRow(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("mirrors")] bool Mirrors,
    [property: JsonPropertyName("shapeIds")] List<string> ShapeIds);

public sealed record SketchLayoutDto(
    [property: JsonPropertyName("groups")] List<SketchGroupRow> Groups,
    [property: JsonPropertyName("shapes")] List<SketchShapeRow> Shapes);

// One shift-marked surface-slope control vertex (from the bridge's OnSlopeControls): the vertex index +
// the height to fit the plane at. Height is mutable so the inspector's per-control input edits it in place
// before Apply.
public sealed class SketchSlopeControl
{
    [JsonPropertyName("idx")] public int Idx { get; set; }
    [JsonPropertyName("height")] public double Height { get; set; }
}

// A stacked layer row (from the bridge's OnLayers): identity + Y offset, for the Layers panel.
public sealed record SketchLayerRow(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("baseY")] double BaseY,
    [property: JsonPropertyName("underside")] UndersideSpec? Underside = null);

public sealed record SketchLayersDto(
    [property: JsonPropertyName("active")] string Active,
    [property: JsonPropertyName("layers")] List<SketchLayerRow> Layers);
