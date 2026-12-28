namespace PgmStudio.Vocabulary;

/// <summary>
/// The <c>kind</c> discriminator of every terrain-paint material — the value a style is tagged, stored and
/// browsed by ("show every voronoi"). It lives here because it is wire vocabulary: the client's editor, the
/// HTTP surface and the <c>style.kind</c> column all have to agree on the same strings, and this is the one
/// leaf all three can reach. The painter's own polymorphic attributes carry the same strings by necessity.
/// </summary>
public static class MaterialKind
{
    public const string Solid = "solid";
    public const string Banded = "banded";
    public const string TeamTint = "teamTint";
    public const string Voronoi = "voronoi";
    public const string Cell = "cell";
    public const string Noise = "noise";
    public const string Turbulence = "turbulence";
    public const string Electric = "electric";
    public const string WallRun = "wallRun";
    public const string WallDiagonal = "wallDiagonal";
    public const string Checker = "checker";
    public const string LogChecker = "logChecker";
    public const string LaidLog = "laidLog";
    public const string WallFrame = "wallFrame";

    /// <summary>The closed set of words a stored style's <c>kind</c> may be — the wire's own vocabulary, and
    /// what the published schema names instead of calling the field a string.
    ///
    /// <para><b>The words and nothing else.</b> What each kind is <em>called</em>, what it draws and what it
    /// takes are answered by <c>GET /api/terrain/patterns</c>, which reads them off the records themselves; a
    /// label beside each word here was a second copy of that, read by nothing once the editor started asking
    /// the route.</para></summary>
    public static readonly string[] All =
    [
        Solid, Banded, TeamTint, Voronoi, Cell, Noise, Turbulence, Electric,
        WallRun, WallDiagonal, Checker, LogChecker, LaidLog, WallFrame,
    ];
}

/// <summary>The parts of a house a preview may be cut to.</summary>
public static class RoomParts
{
    /// <summary>The floor plate.</summary>
    public const string Floor = "floor";

    /// <summary>The walls.</summary>
    public const string Wall = "wall";

    /// <summary>Everything over the walls.</summary>
    public const string Roof = "roof";

    /// <summary>The three, bottom up.</summary>
    public static readonly string[] All = [Floor, Wall, Roof];

    /// <summary>The part a name means, or an empty string for the whole house.</summary>
    public static string Canonical(string? part) => All.Contains(part) ? part! : "";
}

/// <summary>
/// The sample footprints a house style is previewed on, by the <b>shell</b> each names — the room a player
/// stands in, which is what an author reads a building at. A style states nothing about the rectangle it will
/// be stamped over, only storey heights and a roof's pitch, while a ridge follows that rectangle's own
/// proportions: one style on a square and on a long shell is two different roofs rather than one roof
/// stretched.
///
/// <para>The piece a shell is resolved from is two blocks larger on each axis (<c>WX1</c>), and 6×6 is the
/// least shell a room may be (<c>WX2</c>) — which is why the smallest offered is exactly that.</para>
/// </summary>
public static class HouseFootprints
{
    public const string Small = "6x6";
    public const string Square = "8x8";
    public const string Long = "10x15";
    public const string Large = "16x16";

    /// <summary>The four, smallest first, each as the shell it draws.</summary>
    public static readonly (string Id, int Width, int Depth)[] All =
        [(Small, 6, 6), (Square, 8, 8), (Long, 10, 15), (Large, 16, 16)];

    /// <summary>The shell a house is drawn on where its row states none, and what a caller naming none is
    /// answered on.</summary>
    public const string Default = Square;

    /// <summary>The shell a word names, folding anything outside the set onto <see cref="Default"/> — a
    /// picture is how a style is looked at rather than part of the question, so a bad word costs the wrong
    /// proportion and never the picture.</summary>
    public static string Canonical(string? id)
        => All.FirstOrDefault(one => string.Equals(one.Id, id, StringComparison.OrdinalIgnoreCase)).Id ?? Default;

    /// <summary>The piece a footprint's shell resolves out of: two blocks larger on each axis.</summary>
    public static (int Width, int Depth) PieceOf(string? id)
    {
        var found = All.First(one => one.Id == Canonical(id));
        return (found.Width + 2, found.Depth + 2);
    }
}

/// <summary>Which of the two trees a library row is: grown from a species, or cut out of a world.</summary>
public static class TreeForms
{
    /// <summary>The vanilla tree of a named species.</summary>
    public const string Template = "template";

    /// <summary>A tree cut out of a world: the blocks an author placed, carried as the recipe's own body.</summary>
    public const string Copied = "copied";

    public static readonly string[] All = [Template, Copied];

    /// <summary>The name a picker offers each form under.</summary>
    public static string Name(string? form) => Canonical(form) == Copied ? "Copied tree" : "Species";

    /// <summary>What each form is, in one sentence under its name.</summary>
    public static string Describe(string? form) => Canonical(form) switch
    {
        Copied => "Cut block for block from a tree an author built.",
        _ => "A Minecraft tree of a named species.",
    };

    public static string Canonical(string? form) => All.Contains(form) ? form! : Template;
}

/// <summary>The wire words for <c>PlantPalette.Species</c>: six vanilla species and willow.</summary>
public static class TreeSpeciesNames
{
    public static readonly string[] All = ["oak", "birch", "spruce", "jungle", "acacia", "dark oak", "willow"];

    public static string Canonical(string? name) => All.Contains(name) ? name! : All[0];
}

/// <summary>An erratic's shape — the wire words for <c>BoulderForm</c>.</summary>
public static class BoulderForms
{
    /// <summary>One rounded mass standing on the ground, weathered into broad facets.</summary>
    public const string Round = "round";

    /// <summary>Wide, flat parts with their middle at the surface: a low outcrop.</summary>
    public const string Outcrop = "outcrop";

    /// <summary>Three shrinking stones stacked up.</summary>
    public const string Cairn = "cairn";

    public static readonly string[] All = [Round, Outcrop, Cairn];

    /// <summary>The name a picker offers each form under.</summary>
    public static string Name(string? form) => Canonical(form) switch
    {
        Outcrop => "Outcrop",
        Cairn => "Cairn",
        _ => "Round",
    };

    /// <summary>What each form looks like, in one sentence under its name.</summary>
    public static string Describe(string? form) => Canonical(form) switch
    {
        Outcrop => "Wide flat parts, half in the ground.",
        Cairn => "Three shrinking stones stacked up.",
        _ => "One lumpy rounded mass.",
    };

    public static string Canonical(string? form) => All.Contains(form) ? form! : Round;

    /// <summary>How rough each form is where a recipe states no <c>rough</c>, as a share of its size.</summary>
    public static double Share(string? form) => Canonical(form) switch
    {
        Outcrop => 0.3,
        Cairn => 0.15,
        _ => 0.25,
    };
}

public static class BandAxes
{
    /// <summary>Courses down in the blocks of the rule.</summary>
    public const string Depth = "depth";

    /// <summary>In from the landmass's void-facing edge: a cobble rim, two rings of stone brick, then a
    /// field. The bands run as concentric rings round a shape rather than as courses down a column.</summary>
    public const string Inward = "inward";

    /// <summary>Up from a stated world Y, so the bands are pinned to the world rather than to the column and
    /// one span carries a stack of colours landing at the same height in every column it covers.</summary>
    public const string Height = "height";

    /// <summary>By how steeply the ground is inclined, in degrees from level — an angle mask, so one stack
    /// puts meadow on the flat and bare rock on the face of the same hill. A band's number is a span of
    /// degrees rather than a count of blocks.</summary>
    public const string Slope = "slope";

    /// <summary>The axes in the order the editor offers them: down the column, then the three facts about the
    /// ground a stack can be read along instead.</summary>
    public static readonly string[] All = [Depth, Inward, Height, Slope];

    /// <summary>The name the picker offers each axis under.</summary>
    public static string Name(string? axis) => Canonical(axis) switch
    {
        Inward => "Inward",
        Height => "Height",
        Slope => "Slope",
        _ => "Depth",
    };

    /// <summary>What each reads along, in one sentence under its name.</summary>
    public static string Describe(string? axis) => Canonical(axis) switch
    {
        Inward => "In from the edge, as rings round the shape.",
        Height => "Up from a world height.",
        Slope => "By steepness, from flat through sloping to sheer.",
        _ => "Down the column from the top of the ground.",
    };

    /// <summary>What one band claims, along that axis — the caption its number wants. A course is one block,
    /// so a depth or a height is counted in blocks.</summary>
    public static string Extent(string? axis) => Canonical(axis) switch
    {
        Inward => "Rings",
        Slope => "Degrees",
        _ => "Blocks",
    };

    public static string Canonical(string? axis) => All.Contains(axis) ? axis! : Depth;
}

/// <summary>What a band stack answers past its last band — the wire words for <c>BandEnding</c>. Not implied by
/// the axis, which is why it is stated: the two are independent choices.</summary>
public static class BandEndings
{
    /// <summary>The last band claims everything beyond it, carried on unchanged — right where the stack
    /// owns its whole space.</summary>
    public const string Hold = "hold";

    /// <summary>Nothing is claimed past the last band, and whatever is under the stack shows — right where the
    /// stack is a band inside a larger space.</summary>
    public const string HandOver = "handOver";

    /// <summary>The bands recur: past the last band the stack reads again from its first — right where a short
    /// run of beds is meant to cover any distance.</summary>
    public const string Cycle = "cycle";

    public static readonly string[] All = [Hold, HandOver, Cycle];

    /// <summary>The name the picker offers each ending under.</summary>
    public static string Name(string? ending) => Canonical(ending) switch
    {
        HandOver => "Hand over",
        Cycle => "Cycle",
        _ => "Hold",
    };

    /// <summary>What each ending does, in one sentence under its name.</summary>
    public static string Describe(string? ending) => Canonical(ending) switch
    {
        HandOver => "Nothing more is claimed, so what lies under shows.",
        Cycle => "The bands cycle again from the first.",
        _ => "The last band holds past the end.",
    };

    public static string Canonical(string? ending) => All.Contains(ending) ? ending! : Hold;
}

public static class RoofForms
{
    public const string Gable = "gable";
    public const string Flat = "flat";
    public const string Hip = "hip";
    public const string Gambrel = "gambrel";
    public const string Shed = "shed";
    public const string Saltbox = "saltbox";

    /// <summary>Every form a style is read with: the lid every shell has always had, then the slopes, simplest
    /// first.</summary>
    public static readonly string[] All = [Flat, Gable, Hip, Shed, Gambrel, Saltbox];

    /// <summary>The forms a style may be saved with, in the order the editor offers them — every one but the
    /// shed, which <c>HS14</c> complains of on a house, a wing and a porch alike.</summary>
    public static readonly string[] Offered = [.. All.Where(form => form != Shed)];

    /// <summary>The name the picker offers each form under: the glossary's own word for it.</summary>
    public static string Name(string? form) => Canonical(form) switch
    {
        Gable => "Gable",
        Hip => "Hip",
        Shed => "Shed",
        Gambrel => "Gambrel",
        Saltbox => "Saltbox",
        _ => "Flat",
    };

    /// <summary>What each looks like, in one sentence under its name.</summary>
    public static string Describe(string? form) => Canonical(form) switch
    {
        Gable => "Two slopes meeting at a ridge.",
        Hip => "Four slopes, one off every wall.",
        Shed => "One plane leaning off the front.",
        Gambrel => "Steep then shallow, like a barn.",
        Saltbox => "A gable with its ridge off centre.",
        _ => "A flat lid.",
    };

    /// <summary>Fold an unknown or absent form down to the flat lid, so a hand-edited row still stamps.</summary>
    public static string Canonical(string? form) => All.Contains(form) ? form! : Flat;
}

/// <summary>Which wall a porch takes its strip from: a side's <see cref="EdgeWords"/> word, or <see cref="Front"/>,
/// which is not a side at all. <see cref="Front"/> is the default and the answer almost every style wants: the
/// wall the doors are cut through, whichever that turns out to be once the frame has spoken. Naming a side
/// instead pins the porch to a side of the world regardless of where the building's door ends up.</summary>
public static class PorchEdges
{
    public const string Front = "front";

    public static readonly string[] All = [Front, .. EdgeWords.All];

    /// <summary>The name the picker offers each edge under.</summary>
    public static string Name(string? edge) => Canonical(edge) switch
    {
        EdgeWords.North => "North wall",
        EdgeWords.South => "South wall",
        EdgeWords.West => "West wall",
        EdgeWords.East => "East wall",
        _ => "Door wall",
    };

    /// <summary>Which wall each edge is, in one sentence under its name.</summary>
    public static string Describe(string? edge) => Canonical(edge) switch
    {
        EdgeWords.North => "The wall facing north.",
        EdgeWords.South => "The wall facing south.",
        EdgeWords.West => "The wall facing west.",
        EdgeWords.East => "The wall facing east.",
        _ => "Whichever wall the door is cut through.",
    };

    public static string Canonical(string? edge) => All.Contains(edge) ? edge! : Front;
}

/// <summary>Which window a stored style asks for — the wire words for <c>WindowForm</c>. Two of the three are
/// openings rather than glass: a lattice of stairs turned back to back, and a band between a slab sill and a
/// slab lintel.</summary>
public static class WindowForms
{
    public const string None = "none";
    public const string StairLattice = "stairLattice";
    public const string SlabBanded = "slabBanded";
    public const string Pane = "pane";

    /// <summary>The hole and nothing in it — cut and left, which is not the same as asking for none.</summary>
    public const string Open = "open";

    /// <summary>An opening with its two top corners rounded off by upside-down stairs — the door head's trick
    /// on a window.</summary>
    public const string Arched = "arched";

    public static readonly string[] All = [None, StairLattice, SlabBanded, Pane, Open, Arched];

    /// <summary>The name the picker offers each form under.</summary>
    public static string Name(string? form) => Canonical(form) switch
    {
        StairLattice => "Stair lattice",
        SlabBanded => "Slab band",
        Pane => "Panes",
        Open => "Open",
        Arched => "Arched",
        _ => "No windows",
    };

    /// <summary>What each form is, in one sentence under its name.</summary>
    public static string Describe(string? form) => Canonical(form) switch
    {
        StairLattice => "Four stairs in a square, open in the middle.",
        SlabBanded => "A gap between a slab below and a slab above.",
        Pane => "Glazed panes fill the opening.",
        Open => "An opening with nothing in it.",
        Arched => "An opening with its top corners rounded.",
        _ => "The wall is left whole.",
    };

    public static string Canonical(string? form) => All.Contains(form) ? form! : None;
}

/// <summary>How a doorway's top course is dressed (<c>door_head_form</c>). A head is what carries the wall over
/// the opening; the door is what fills it, and they are different questions with different closed sets.</summary>
public static class DoorHeadForms
{
    public const string None = "none";
    public const string Arched = "arched";

    public static readonly (string Id, string Name)[] All =
    [
        (None, "Square"),
        (Arched, "Arched"),
    ];

    public static string Canonical(string? form) => All.Any(entry => entry.Id == form) ? form! : None;
}

/// <summary>What spans the middle of an arched head on an opening wider than its two corners.</summary>
public static class DoorHeadFills
{
    public const string UpperSlab = "upperSlab";
    public const string Solid = "solid";

    public static readonly (string Id, string Name)[] All =
    [
        (UpperSlab, "Upside-down slab"),
        (Solid, "Whole block"),
    ];

    public static string Canonical(string? fill) => All.Any(entry => entry.Id == fill) ? fill! : UpperSlab;
}
