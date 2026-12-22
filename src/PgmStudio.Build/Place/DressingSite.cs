using PgmStudio.Build.Dressing;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>What the operations of placed props read and write: the dressed ground and what was placed so far.</summary>
public sealed class DressingSite
{
    private readonly GroundClaims claims;
    private readonly List<PieceId> owners = [];
    private readonly List<PropClip> clips = [];
    private readonly Dictionary<string, int> counts = new(StringComparer.Ordinal);
    private readonly Lazy<WayThrough?> ways;
    private readonly Lazy<IReadOnlyDictionary<Footing, Footing>> groups;

    /// <summary>The site of the props among <paramref name="pieces"/> on the ground <paramref name="context"/> reads.</summary>
    public DressingSite(VoxelWorld world, WorldProvenance log, DressingContext context, IReadOnlyList<Piece> pieces)
    {
        (World, Log, Context) = (world, log, context);
        claims = new GroundClaims(log, layer => layer.Length > 0 ? context.SurfaceByLayer?.GetValueOrDefault(layer) : context.SurfaceTop,
            RulePolicy.Minimal ? 0 : DressingLimits.StructureClearance, context.Things);
        ways = new(context.Ways);
        groups = new(() => HouseOperations.Groups(pieces));
        Answers.AddRange(PropAnswers.Stranded(context));
        Answers.AddRange(PropAnswers.UnheldFaces(context.Props));
    }

    /// <summary>The world the props are placed in.</summary>
    public VoxelWorld World { get; }

    /// <summary>The log their blocks are committed to.</summary>
    public WorldProvenance Log { get; }

    /// <summary>What is kept clear and where the ground stands.</summary>
    public DressingContext Context { get; }

    /// <summary>What the placing says of the props.</summary>
    public List<Finding> Answers { get; } = [];

    /// <summary>The paved cells of each road copy laid so far, by the road's id.</summary>
    public List<(string Id, IReadOnlyList<(int X, int Z)> Cells)> Roads { get; } = [];

    /// <summary>Every block of each building and boulder placed.</summary>
    public List<PropStamp> Stamps { get; } = [];

    /// <summary>Who built the copied trees that stand.</summary>
    public List<string> TreeBuilders { get; } = [];

    /// <summary>Who built the schematics that stand.</summary>
    public List<string> SchematicBuilders { get; } = [];

    /// <summary>The ways between the board's waypoints, or null on ground without any.</summary>
    public WayThrough? Ways => ways.Value;

    /// <summary>The group of near buildings each building's footing belongs to.</summary>
    public IReadOnlyDictionary<Footing, Footing> Groups => groups.Value;

    /// <summary>Who holds which ground, as the asking copies see it.</summary>
    public GroundClaims.LayerClaims Claims<T>(PropCopies<T> copies, string? part = null) where T : PlacedProp =>
        claims.On(copies.Prop.Layer, copies.Id.Kind, copies.Id.Unit, part);

    /// <summary>Counts what <paramref name="copies"/> laid and lists them in the log where they are <paramref name="listed"/>.</summary>
    public void Place<T>(PropCopies<T> copies, PlacedCopies placed, bool listed = true) where T : PlacedProp
    {
        foreach (var (piece, cells) in copies.Pieces.Zip(placed.Cells))
            if (cells.Count > 0) Raise(piece, listed);
        clips.AddRange((placed.Clipped ?? []).Select(clip =>
            new PropClip(copies.Id.At(clip.Copy), clip.X, clip.Y, clip.Z, clip.Wanted, clip.Stood)));
        Count(copies.Id.Kind, placed.Count);
    }

    /// <summary>Notes that <paramref name="piece"/> stands, and lists it in the log where it is <paramref name="listed"/>.</summary>
    public void Raise(Piece piece, bool listed = true)
    {
        owners.Add(piece.Id);
        if (listed) Log.List(piece);
    }

    /// <summary>Adds <paramref name="count"/> to what was placed of a kind.</summary>
    public void Count(string kind, int count) => counts[kind] = counts.GetValueOrDefault(kind) + count;

    /// <summary>What was placed and what was said of it.</summary>
    public DressingPlacement Placement => new(
        Plants: Of(PieceKinds.Flora), Boulders: Of(PieceKinds.Boulder), Trees: Of(PieceKinds.Tree), PathCells: Of(PieceKinds.Stroke),
        FluidCells: Of(PieceKinds.Fluid), Houses: Of(PieceKinds.House), Chests: Of(PieceKinds.Chest), Clouds: Of(PieceKinds.Cloud),
        Schematics: Of(PieceKinds.Schematic),
        Owners: Held(owners), Declined: Held(Answers), Builders: Held(TreeBuilders), Makers: Held(SchematicBuilders),
        Stamped: Held(Stamps), Record: owners.Count > 0 ? Log : null, Clipped: Held(clips));

    private int Of(string kind) => counts.GetValueOrDefault(kind);

    private static List<T>? Held<T>(List<T> said) => said.Count > 0 ? said : null;
}
