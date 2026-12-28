using System.Text.Json.Serialization;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>What a house stands on: a plate downward from the floor, and a footing.</summary>
public sealed record Foundation
{
    /// <summary>How many courses the plate has, 0 for a house without one.</summary>
    public int Depth { get; init; } = 1;

    /// <summary>Whether a course rings the plate one block proud on every side.</summary>
    public bool Footing { get; init; }
}

/// <summary>The courses of a wall that stay open, counted from 1 over the floor.</summary>
/// <param name="From">The first open course.</param>
/// <param name="To">The last open course.</param>
public sealed record OpenCourses(int From, int To)
{
    /// <summary>Whether <paramref name="course"/> is open.</summary>
    public bool Holds(int course) => course >= From && course <= To;
}

/// <summary>One storey of a house: its height, its walls, its posts, its windows and its floor.</summary>
public sealed record Storey
{
    /// <summary>The least air a storey leaves a player.</summary>
    public const int LeastHeadroom = 3;

    /// <summary>Blocks of air between this floor and the next thing over it, three at least.</summary>
    public int Clear { get; init; } = LeastHeadroom;

    /// <summary>The courses of its wall that stay open, or null for a closed wall.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public OpenCourses? Open { get; init; }

    /// <summary>Whether a post stands at every corner.</summary>
    public bool Posts { get; init; } = true;

    /// <summary>How far apart posts stand between the corners, 0 for none.</summary>
    public int Bays { get; init; }

    /// <summary>Whether a ring course lies over its clear height.</summary>
    public bool Head { get; init; }

    /// <summary>The windows through its walls.</summary>
    public WindowStyle Windows { get; init; } = new();

    /// <summary>How many blocks in from the walls a border of its floor reaches, 0 for none.</summary>
    public int Border { get; init; }

    /// <summary>How far in from the walls a middle plate of its floor starts, 0 for none.</summary>
    public int Inlay { get; init; }

    /// <summary>The air a player stands in.</summary>
    [JsonIgnore]
    public int Headroom => Math.Max(LeastHeadroom, Clear);

    /// <summary>How many courses of wall it spends, the slab or head over it included.</summary>
    public int Courses(bool topmost) => Headroom + (topmost && !Head ? 0 : 1);

    /// <summary>Whether <paramref name="course"/>, counted from 1 over its floor, is its <see cref="Head"/>.</summary>
    public bool IsHead(int course) => Head && course == Headroom + 1;

    /// <summary>The part a floor cell <paramref name="ring"/> blocks in from the nearest wall is.</summary>
    public string FloorAt(int ring) =>
        ring <= 0 ? StampParts.Floor : ring <= Border ? StampParts.Border : Inlay > 0 && ring >= Inlay ? StampParts.Inlay : StampParts.Floor;

    /// <summary>The places of the posts between two corners, laid out from both ends.</summary>
    /// <param name="lo">The place of the one corner.</param>
    /// <param name="hi">The place of the other corner.</param>
    public IEnumerable<int> BaysAlong(int lo, int hi)
    {
        if (Bays <= 0) yield break;
        var run = hi - lo;
        var bays = (int)Math.Round((double)run / Math.Max(2, Bays), MidpointRounding.AwayFromZero);
        for (var index = 1; index < bays; index++)
            yield return 2 * index <= bays ? lo + Share(index) : hi - Share(bays - index);

        int Share(int count) => (int)Math.Round((double)count * run / bays, MidpointRounding.AwayFromZero);
    }
}

/// <summary>What the slopes of a roof are laid in.</summary>
public enum RoofLaid
{
    /// <summary>Whole blocks.</summary>
    Blocks,

    /// <summary>Stairs on whole courses.</summary>
    Stairs,

    /// <summary>Slabs, so the roof climbs in half courses.</summary>
    Slabs,
}

/// <summary>The roof of a house.</summary>
public sealed record RoofStyle
{
    /// <summary>The shape its slopes make over the walls.</summary>
    public RoofForm Form { get; init; } = RoofForm.Gable;

    /// <summary>The rise per block inward, in courses, or half courses on a roof of slabs.</summary>
    public int Pitch { get; init; } = 1;

    /// <summary>What the slopes are laid in.</summary>
    public RoofLaid Laid { get; init; } = RoofLaid.Blocks;

    /// <summary>How far the roof reaches past the walls, in blocks.</summary>
    public int Overhang { get; init; } = 1;

    /// <summary>Whether the ridge belongs to the edge of the roof instead of its slopes.</summary>
    public bool RidgeCap { get; init; }

    /// <summary>Whether a ridge one block wide ends in a slab on a roof of stairs.</summary>
    public bool RidgeSlab { get; init; } = true;

    /// <summary>Whether a flat roof has a hole in its middle.</summary>
    public bool Hole { get; init; }

    /// <summary>The window through each gable face, its sill counted from the wall top.</summary>
    public WindowStyle GableWindows { get; init; } = new();

    /// <summary>Whether the roof climbs half a block at a time.</summary>
    [JsonIgnore]
    public bool InHalves => Laid == RoofLaid.Slabs;
}

/// <summary>A porch: a strip of the plan the walls give up, under a roof of its own.</summary>
public sealed record PorchStyle
{
    /// <summary>How deep a strip the walls give up, in blocks.</summary>
    public int Depth { get; init; } = 2;

    /// <summary>How far the deck stops short of each end of its wall.</summary>
    public int Inset { get; init; }

    /// <summary>The wall that gives the strip up, or null for the one with the door.</summary>
    public Side? Edge { get; init; }

    /// <summary>The form of the canopy, which climbs as the roof of the house does.</summary>
    public RoofForm Roof { get; init; } = RoofForm.Gable;

    /// <summary>Whether a fence stands along the open edges of the deck.</summary>
    public bool Rail { get; init; } = true;
}

/// <summary>The way into a house.</summary>
public sealed record Doorway
{
    /// <summary>The width a house's opening is cut at where its doorway states none.</summary>
    public const int DefaultWidth = 2;

    /// <summary>What fills the opening.</summary>
    public DoorMaterial Door { get; init; } = DoorMaterial.Air;

    /// <summary>The beam over the opening.</summary>
    public DoorHeadStyle Head { get; init; } = new();

    /// <summary>How wide the opening is, or null for the default.</summary>
    public int? Width { get; init; }

    /// <summary>How tall the opening is before the head is laid into its top course.</summary>
    public int Height { get; init; } = 3;

    /// <summary>The width a house's own opening is cut at.</summary>
    [JsonIgnore]
    public int CutWidth => Math.Max(1, Width ?? DefaultWidth);

    /// <summary>The clear height the doorway leaves under its head, in blocks.</summary>
    [JsonIgnore]
    public decimal Clearance =>
        DoorMaterials.Of(Door).Opens ? Math.Min(2, Height)
        : !Head.Fits(CutWidth, Height) ? Height
        : Height - (Head.Fill == DoorHeadFill.UpperSlab ? 0.5m : 1m);
}

/// <summary>The form of a house: its parts and their sizes, which a paint then colours.</summary>
public sealed record HouseStyle
{
    /// <summary>What the house stands on.</summary>
    public Foundation Foundation { get; init; } = new();

    /// <summary>Its storeys, the ground storey first; one at least.</summary>
    public IReadOnlyList<Storey> Storeys { get; init; } = [new Storey { Clear = 5 }];

    /// <summary>Everything above the walls.</summary>
    public RoofStyle Roof { get; init; } = new();

    /// <summary>The strip of plan given up to a porch, or null for none.</summary>
    public PorchStyle? Porch { get; init; }

    /// <summary>The wall it fronts on, or null for a longer side.</summary>
    public Side? Front { get; init; }

    /// <summary>How far beam ends run past the corners between two storeys, 0 for none.</summary>
    public int Beams { get; init; }

    /// <summary>The way in.</summary>
    public Doorway Doorway { get; init; } = new();

    /// <summary>Courses of wall from the floor to the roof.</summary>
    [JsonIgnore]
    public int WallCourses => Storeys.Index().Sum(storey => storey.Item.Courses(storey.Index == Storeys.Count - 1));

    /// <summary>The course the floor of each storey lies on, 0 for the ground storey.</summary>
    [JsonIgnore]
    public IReadOnlyList<int> StoreyFloors =>
        [.. Storeys.Select((_, level) => Storeys.Take(level).Sum(under => under.Courses(topmost: false)))];

    /// <summary>The highest course a flat lid reaches over the floor.</summary>
    [JsonIgnore]
    public int TopCourse => this.TopCourseOver(0, 0);

    /// <summary>Whether two forms state the same, storey for storey.</summary>
    public bool Equals(HouseStyle? other) =>
        other is not null && Foundation == other.Foundation && Storeys.SequenceEqual(other.Storeys) && Roof == other.Roof
        && Porch == other.Porch && Front == other.Front && Beams == other.Beams && Doorway == other.Doorway;

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Foundation, Storeys.Count, Storeys[0], Roof, Porch, Front, Beams, Doorway);

    /// <summary>The wool room of a map that states none.</summary>
    public static HouseStyle Wool { get; } = new()
    {
        Storeys = [new Storey { Clear = 7, Posts = false, Open = new OpenCourses(6, 6) }],
        Roof = new RoofStyle { Form = RoofForm.Flat, Overhang = 0, Hole = true },
        Doorway = new Doorway { Door = DoorMaterial.StainedGlassPane },
    };

    /// <summary>The spawn of a map that states none.</summary>
    public static HouseStyle Spawn { get; } = Wool with { Doorway = new Doorway { Height = 4 } };

    /// <summary>The highest course either built-in room reaches.</summary>
    public static int MaxTopCourse { get; } = Math.Max(Wool.TopCourse, Spawn.TopCourse);
}

/// <summary>How high a house reaches over its floor.</summary>
public static class HouseHeights
{
    private const int LongerThanAnyPorch = 64;

    /// <summary>The highest course of a house over walls of that size.</summary>
    /// <param name="style">The form.</param>
    /// <param name="width">The size of its walls along x.</param>
    /// <param name="depth">The size of its walls along z.</param>
    /// <param name="front">The wall with its door, or null for its own choice.</param>
    public static int TopCourseOver(this HouseStyle style, int width, int depth, Side? front = null)
    {
        var (roof, top) = (style.Roof, style.WallCourses + 1);
        var ground = ColumnRect.FromSize(0, 0, Math.Max(1, width), Math.Max(1, depth));
        return roof.Form == RoofForm.Flat ? top : new RoofField(roof.Form, ground, Math.Max(0, roof.Overhang), top, Math.Max(1, roof.Pitch),
            front ?? style.Porch?.Edge ?? style.Front ?? HouseDesign.DefaultFront(ground), roof.InHalves).Peak;
    }

    /// <summary>How many courses the canopy of a porch climbs, 0 without a porch.</summary>
    public static int PorchCanopyRise(this HouseStyle style)
    {
        if (style.Porch is not { Depth: > 0 } porch) return 0;
        var overhang = Math.Max(0, style.Roof.Overhang);
        var depth = Math.Max(1, porch.Depth);
        var field = new RoofField(porch.Roof, ColumnRect.FromSize(0, 0, LongerThanAnyPorch, depth), overhang, 0,
                                  Math.Max(1, style.Roof.Pitch), Side.North, style.Roof.InHalves);
        var written = Enumerable.Range(-overhang, depth + overhang).Select(z => field.At(new Column(0, z)).Crown).ToList();
        return written.Max() - written.Min();
    }
}
