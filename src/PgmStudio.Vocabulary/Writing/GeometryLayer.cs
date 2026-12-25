namespace PgmStudio.Vocabulary;

/// <summary>The rules that keep every geometric answer in <c>PgmStudio.Geom</c>, and the folders they leave alone.</summary>
public static class GeometryLayer
{
    public static readonly CheckRule Trigonometry = new("geom-trig",
        "Sine, cosine, arc tangent, square root and pi are asked of Geom.");
    public static readonly CheckRule CellCentre = new("geom-cell-centre",
        "A point becomes a cell through Geom, never by rounding half a block.");
    public static readonly CheckRule Grouping = new("geom-grouping",
        "Touching cells and shapes are grouped by Geom, never by a union-find written in place.");
    public static readonly CheckRule Lookalike = new("geom-lookalike",
        "A method takes and returns Geom's types only where Geom has no method of the same signature.");
    public static readonly CheckRule Symmetry = new("geom-symmetry",
        "Only the reader asks the fold for a team image.");
    public static readonly CheckRule Inside = new("geom-inside",
        "Whether a point lies in a rectangle is asked of the rectangle.");
    public static readonly CheckRule Distance = new("geom-distance",
        "A distance is asked of Geom, never summed from squares in place.");
    public static readonly CheckRule Neighbourhood = new("geom-neighbourhood",
        "The cells round a cell are asked of Geom, never walked with offset loops.");
    public static readonly CheckRule Turn = new("geom-turn",
        "A direction is turned or reflected by Geom, never by swapping or negating its parts.");
    public static readonly CheckRule Coordinate = new("geom-coordinate",
        "Arithmetic and comparisons on coordinates happen in Geom; a caller passes coordinates to Geom whole.");

    public static readonly CheckRule Manifest = new("geom-manifest",
        "Every public member of Geom has a line in tools/geom-api.tsv naming its home in the kernel and its purpose.");
    public static readonly CheckRule Twin = new("geom-twin",
        "Two public members of Geom with one name take different values once each value is read in its one form.");
    public static readonly CheckRule BodyTwin = new("geom-body-twin",
        "Two members of Geom never hold the same body under other names.");
    public static readonly CheckRule Direction = new("geom-direction",
        "A kernel atom names no operation and no domain type, and an operation names no domain type.");
    public static readonly CheckRule Word = new("geom-word",
        "A kernel atom or an operation takes no string, since a word of the game is not geometry.");

    /// <summary>The rules that hold Geom itself to its kernel, read against tools/geom-api.tsv.</summary>
    public static readonly IReadOnlyList<CheckRule> KernelRules = [Manifest, Twin, BodyTwin, Direction, Word];

    /// <summary>Every geometry rule, in the order a report lists them.</summary>
    public static readonly IReadOnlyList<CheckRule> Rules =
        [Trigonometry, CellCentre, Grouping, Lookalike, Symmetry, Inside, Distance, Neighbourhood, Turn, Coordinate];

    /// <summary>The members of Geom to ask in place of what a rule catches, by rule id, as tools/geom-api.tsv names them.</summary>
    public static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Answers = new Dictionary<string, IReadOnlyList<string>>
    {
        [Trigonometry.Id] = ["Heading.YawTo", "Heading.Direction", "Vec3.Turned", "Vec3.Length", "Column.DistanceTo"],
        [CellCentre.Id] = ["Column.Holding", "Column.OnHalves", "RegionSpan.Blocks"],
        [Grouping.Id] = ["Columns.Components", "Columns.Reached"],
        [Inside.Id] = ["ColumnRect.Contains", "Rectangle.Contains", "RegionSpan.Contains", "BlockCuboid.Contains"],
        [Distance.Id] = ["Column.DistanceTo", "Ellipse.Contains", "Polyline.Nearest", "Columns.DistanceTo"],
        [Neighbourhood.Id] = ["Column.Beside", "Column.Steps", "Columns.Rings", "Columns.Grown", "BlockStep.Faces"],
        [Turn.Id] = ["Turns.Direction", "Turns.Linear", "Turns.About", "Sides.Opposite", "Sides.Turned"],
        [Coordinate.Id] =
        [
            "Column.Shifted", "Column.Toward", "Column.Centre", "Column.StepsTo", "ColumnRect.Contains", "ColumnRect.Shifted",
            "Rectangle.Shifted", "Sides.Toward", "BlockStep.From",
        ],
    };

    /// <summary>Repository paths the rules leave alone: Geom, the fields below it, its browser twin, frozen migrations and Minecraft's block facts.</summary>
    public static readonly IReadOnlyList<string> Exempt =
    [
        "src/PgmStudio.Geom/",
        "src/PgmStudio.Fields/",
        "src/PgmStudio.Client/wwwroot/js/studio/geometry/",
        "src/PgmStudio.Migrations/",
        "src/PgmStudio.Minecraft/Blocks/BlockGeometry.cs",
    ];

    /// <summary>Folders whose x and z are the pixels of a picture, which <see cref="Coordinate"/> leaves alone.</summary>
    public static readonly IReadOnlyList<string> Pixels = ["src/PgmStudio.Render/Image/"];

    /// <summary>Paths outside Geom that may ask the fold for an image: the intent, and the screens that draw ghost images.</summary>
    public static readonly IReadOnlyList<string> SymmetryCallers = ["src/PgmStudio.Intent/Symmetry/", "src/PgmStudio.Client/"];
}
