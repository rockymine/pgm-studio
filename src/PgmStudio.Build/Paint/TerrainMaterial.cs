using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using PgmStudio.Fields.Noise;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Paint;

/// <summary>Where a block sits for the material resolver: its place and how the edge and the slope run there.</summary>
/// <param name="X">World x.</param>
/// <param name="Y">World y.</param>
/// <param name="Z">World z.</param>
/// <param name="OnTop">Whether it is laid on top of a column.</param>
/// <param name="DepthFromTop">Courses below the top of what the rule lays there.</param>
/// <param name="TeamData">The owning team's colour nibble, -1 neutral.</param>
/// <param name="PerimeterArc">Arc index along the void-facing wall, -1 off it.</param>
/// <param name="HeightFromBottom">Courses above the floor of the span.</param>
/// <param name="PerimeterTurn">How sharply the wall turns here, in degrees.</param>
/// <param name="PerimeterRun">The axis the wall runs along, 0 off a wall.</param>
/// <param name="Inset">Steps in from the void-facing edge, -1 off the footprint.</param>
/// <param name="SlopeDegrees">Surface incline over the column, 0 to 89 degrees.</param>
public readonly record struct MaterialContext(int X, int Y, int Z, bool OnTop, int DepthFromTop, int TeamData = -1, int PerimeterArc = -1, int HeightFromBottom = 0, int PerimeterTurn = 0, int PerimeterRun = 0, int Inset = -1, int SlopeDegrees = 0)
{
    private readonly Column? sample;

    /// <summary>Whether the cell belongs to a team (a colour is available for a team-tinted material).</summary>
    public bool HasTeam => TeamData >= 0;

    /// <summary>Where a pattern reads its field in the plane: the canonical cell of a fold, else the cell itself.</summary>
    public Column Sample
    {
        get => sample ?? (X, Z);
        init => sample = value;
    }

    private readonly Column? stands;

    /// <summary>The column the ground a stack follows is read at: <see cref="Sample"/> unless stated.</summary>
    public Column Stands
    {
        get => stands ?? Sample;
        init => stands = value;
    }

    /// <summary>The averaged ground a following height stack counts from, or null without terrain.</summary>
    public SmoothedGround? Ground { get; init; }

    /// <summary>The height a band stack counts from: the floor of a house, else 0.</summary>
    public int Floor { get; init; }

    /// <summary>How the symmetry image this block is painted on turns a direction its material states.</summary>
    public Turn Turn { get; init; }
}

/// <summary>Which distance a <see cref="BandStack"/> is read along.</summary>
[JsonConverter(typeof(BandAxisConverter))]
public enum BandAxis
{
    /// <summary>Courses down in what the rule lays.</summary>
    Depth,

    /// <summary>Rings in from the edge at the void.</summary>
    Inward,

    /// <summary>Courses up from the world height <see cref="BandedMaterial.From"/>.</summary>
    Height,

    /// <summary>Degrees of incline of the ground, for the whole column.</summary>
    Slope
}

/// <summary>Writes a <see cref="BandAxis"/> as its word.</summary>
public sealed class BandAxisConverter() : JsonStringEnumConverter<BandAxis>(JsonNamingPolicy.CamelCase);

/// <summary>What a paint rule lays: a block, a stack, a team tint or a pattern, told apart by <c>kind</c>.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(SolidMaterial), "solid")]
[JsonDerivedType(typeof(BandedMaterial), "banded")]
[JsonDerivedType(typeof(TeamTintedMaterial), "teamTint")]
[JsonDerivedType(typeof(VoronoiBands), "voronoi")]
[JsonDerivedType(typeof(CellPalette), "cell")]
[JsonDerivedType(typeof(PlainStops), "noise")]
[JsonDerivedType(typeof(TurbulenceStops), "turbulence")]
[JsonDerivedType(typeof(ElectricStops), "electric")]
[JsonDerivedType(typeof(WallRunMaterial), "wallRun")]
[JsonDerivedType(typeof(WallDiagonalMaterial), "wallDiagonal")]
[JsonDerivedType(typeof(CheckerMaterial), "checker")]
[JsonDerivedType(typeof(LogCheckerMaterial), "logChecker")]
[JsonDerivedType(typeof(LaidLogMaterial), "laidLog")]
[JsonDerivedType(typeof(WallFrameMaterial), "wallFrame")]
public abstract record TerrainMaterial
{
    /// <summary>The block at a position: what the picked entry lays, or stone where none is picked.</summary>
    public virtual (int Id, int Data) Resolve(in MaterialContext ctx) => Pick(in ctx)?.Resolve(in ctx) ?? (Blocks.Stone, 0);

    /// <summary>The pattern: which entry a position gets, or null where it names none.</summary>
    public virtual TerrainMaterial? Pick(in MaterialContext ctx) => null;

    /// <summary>Every material the pattern picks from, in the order the document states them.</summary>
    public virtual IReadOnlyList<MaterialEntry> Entries() => [];

    /// <summary>The block a material without entries lays, or null.</summary>
    public virtual (int Id, int Data)? Block() => null;

    /// <summary>Whether the pattern draws fixtures on a wall, such as stripes, a frame or a laid log.</summary>
    public virtual bool Draws() => false;

    /// <summary>How the pattern samples its field, or null for one that samples none.</summary>
    public virtual Sampling? Sampled() => null;
}

/// <summary>One block everywhere.</summary>
public sealed record SolidMaterial(int Id, int Data = 0) : TerrainMaterial
{
    public override (int Id, int Data) Resolve(in MaterialContext ctx) =>
        (Id, BlockGeometry.Turned(Id, Data, ctx.Turn));

    /// <inheritdoc/>
    public override (int Id, int Data)? Block() => (Id, Data);
}

/// <summary>What a material can be asked <b>without a cell to ask it at</b>.</summary>
public static class Materials
{
    private static readonly IReadOnlyDictionary<Type, string> Kinds = typeof(TerrainMaterial)
        .GetCustomAttributes<JsonDerivedTypeAttribute>().ToDictionary(kind => kind.DerivedType, kind => (string)kind.TypeDiscriminator!);

    /// <summary>The <c>kind</c> word a material is stored under.</summary>
    public static string KindOf(TerrainMaterial material) => Kinds[material.GetType()];

    /// <summary>Whether this material writes nothing at every cell.</summary>
    public static bool IsAir(this TerrainMaterial? material) =>
        material is null or SolidMaterial { Id: Blocks.Air };

    /// <summary>Every block a material can lay, patterns walked to their leaves.</summary>
    public static IEnumerable<(int Id, int Data)> Laid(TerrainMaterial? material) =>
        material is null ? [] : material.Block() is { } block ? [block] : material.Entries().SelectMany(entry => Laid(entry.Material));

    /// <summary>A material and every material inside it.</summary>
    public static IEnumerable<TerrainMaterial> Within(TerrainMaterial material) =>
        [material, .. material.Entries().Select(entry => entry.Material).OfType<TerrainMaterial>().SelectMany(Within)];

    /// <summary>The first material under the height and slope stacks a column stands in.</summary>
    public static TerrainMaterial Decided(TerrainMaterial material, in MaterialContext ctx)
    {
        while (material is BandedMaterial { Axis: BandAxis.Slope or BandAxis.Height } graded
               && graded.Pick(in ctx) is { } chosen)
            material = chosen;
        return material;
    }
}

/// <summary>A <see cref="BandStack"/> read along a stated distance.</summary>
/// <param name="Stack">The bands and what follows the last.</param>
/// <param name="Axis">The distance the bands are read along.</param>
/// <param name="Beyond">What shows where the stack claims nothing, stone when left out.</param>
/// <param name="From">World height of the first band, on the height axis.</param>
/// <param name="Follow">Percent of the ground's rise and fall the bands take.</param>
/// <param name="Reach">Cells either side the followed ground is averaged over.</param>
/// <param name="Dip">Blocks of lift per block east and south, on the height axis.</param>
/// <param name="Fold">Blocks of lift from noise, on the height axis.</param>
public sealed record BandedMaterial(
    BandStack Stack,
    BandAxis Axis = BandAxis.Depth,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] TerrainMaterial? Beyond = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int From = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int Follow = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Reach = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] BedDip? Dip = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] double Fold = 0)
    : TerrainMaterial
{
    /// <summary>The <see cref="Reach"/> of a stack that states none.</summary>
    public const int DefaultReach = 16;

    /// <summary>The widest reach a stack may state, in cells either side.</summary>
    public const int MaxReach = 64;

    /// <summary>The width of one fold's lattice cell, in blocks.</summary>
    public const int FoldCell = 24;

    /// <summary>The most a stack may fold its beds, in blocks.</summary>
    public const double MaxFold = 64;

    private const int FoldOctaves = 3;
    private const int FoldSeed = 171;

    /// <inheritdoc/>
    public override IReadOnlyList<MaterialEntry> Entries()
    {
        var bands = MaterialEntry.Listed("stack", Stack?.Bands, band => band.Material);
        return Beyond is null ? bands : [.. bands, new("beyond", Beyond, Fallback: true)];
    }

    /// <inheritdoc/>
    public override TerrainMaterial? Pick(in MaterialContext ctx)
    {
        if (Stack is null) return Beyond;
        var step = Axis switch
        {
            BandAxis.Inward => ctx.Inset,
            BandAxis.Height => ctx.Y - ctx.Floor - From - Lift(in ctx),
            BandAxis.Slope => ctx.SlopeDegrees,
            _ => ctx.DepthFromTop,
        };
        var cyclesBelow = Axis == BandAxis.Height && Stack.Ending == BandEnding.Cycle;
        if (step < 0 && !cyclesBelow) return Beyond;
        return Stack.At(step).Material ?? Beyond;
    }

    private int Lift(in MaterialContext ctx)
    {
        var (x, z) = ctx.Sample;
        var lift = 0.0;
        var follow = Math.Clamp(Follow, 0, 100);
        if (follow > 0 && ctx.Ground is { } ground
            && ground.Height(ctx.Stands.X, ctx.Stands.Z, Math.Clamp(Reach ?? DefaultReach, 1, MaxReach)) is { } height)
            lift = height * follow / 100.0;
        if (Dip is { } dip) lift += dip.LiftAt(x, z);
        if (Fold > 0)
            lift += Math.Clamp(Fold, 0, MaxFold) * ValueNoise.Fractal(x, z, FoldCell, FoldOctaves, FoldSeed);
        return (int)Math.Round(lift, MidpointRounding.AwayFromZero);
    }
}

/// <summary>The hash of a material that holds a list.</summary>
internal static class MaterialHash
{
    public static int Of<T>(IEnumerable<T> items)
    {
        var hash = new HashCode();
        foreach (var item in items) hash.Add(item);
        return hash.ToHashCode();
    }
}

/// <summary>A block in the colour of the team that owns the cell, or <paramref name="Neutral"/> on land of no team.</summary>
public sealed record TeamTintedMaterial(int BlockId, TerrainMaterial Neutral) : TerrainMaterial
{
    public override (int Id, int Data) Resolve(in MaterialContext ctx)
        => ctx.HasTeam ? (BlockId, ctx.TeamData) : Neutral?.Resolve(in ctx) ?? (Blocks.Stone, 0);

    /// <inheritdoc/>
    public override IReadOnlyList<MaterialEntry> Entries() => [new("neutral", Neutral, Fallback: true)];
}
