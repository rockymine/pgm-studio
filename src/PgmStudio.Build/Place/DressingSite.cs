using PgmStudio.Measures;
using PgmStudio.Build.Reading;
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
    private readonly Dictionary<string, int> counts = new(StringComparer.Ordinal);
    private readonly Lazy<WayThrough?> ways;

    /// <summary>The site of the props on the ground <paramref name="context"/> reads.</summary>
    public DressingSite(VoxelWorld world, WorldProvenance log, DressingContext context)
    {
        (World, Log, Context) = (world, log, context);
        claims = new GroundClaims(log, layer => layer.Length > 0 ? context.SurfaceByLayer?.GetValueOrDefault(layer) : context.SurfaceTop,
            RulePolicy.Minimal ? 0 : DressingLimits.StructureClearance, context.DrawnPieces);
        ways = new(context.Ways);
        Answers.AddRange(PropAnswers.Stranded(context));
        foreach (var drawn in log.Steps.Select(step => step.Piece).Distinct().Where(piece => context.DrawnPieces?.Contains(piece.At(0)) == true))
            foreach (var row in PlacementRules.For(drawn.Kind, null, drawn.Unit, null, context.Lines).Replaced) Lifted.Add((drawn, row));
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
    public List<(PieceId Piece, IReadOnlyList<Column> Cells)> Roads { get; } = [];

    /// <summary>Every block of each building and boulder placed.</summary>
    public List<StatedPiece> Stamps { get; } = [];

    /// <summary>Every block of a prop that did not land.</summary>
    public List<PropClip> Clips { get; } = [];

    /// <summary>Who built the copied trees that stand.</summary>
    public List<string> TreeBuilders { get; } = [];

    /// <summary>Who built the other stated recipes that stand.</summary>
    public List<string> ObjectBuilders { get; } = [];

    /// <summary>The studio rows a line of the map takes off a piece.</summary>
    public HashSet<(PieceId Piece, string Row)> Lifted { get; } = [];

    /// <summary>The distances the map's own lines keep a piece at.</summary>
    public List<StatedDistance> Distances { get; } = [];

    /// <summary>What the map's own lines let a piece lose.</summary>
    public List<StatedLoss> Losses { get; } = [];

    /// <summary>Records how the finished map judges each of <paramref name="pieces"/>.</summary>
    public void Judged(IEnumerable<Piece> pieces, CountingLines counting)
    {
        foreach (var piece in pieces)
        {
            foreach (var row in counting.Replaced) Lifted.Add((piece.Id, row));
            Distances.AddRange(counting.Own.Select(row => new StatedDistance(piece.Id, row.Name, row.Against!, (int)row.Limits[0].Low!.Value)));
            Losses.AddRange(counting.Losses.Select(line => line with { Piece = piece.Id }));
        }
    }

    /// <summary>The ways between the board's waypoints, or null on ground without any.</summary>
    public WayThrough? Ways => ways.Value;

    /// <summary>Who holds which ground, as <paramref name="prop"/> sees it.</summary>
    public GroundClaims.LayerClaims Claims(PlacedProp prop) => claims.On(prop.Layer);

    /// <summary>Counts the columns an overlay covered, and keeps those of a road.</summary>
    public void Cover(Piece piece, IReadOnlyList<Column> covered)
    {
        if (covered.Count > 0) Raise(piece, listed: false);
        Count(piece.Id.Kind, covered.Count);
        if (piece.Id.Kind == PieceKinds.Path && covered.Count > 0) Roads.Add((piece.Id, covered));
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
        Plants: Of(PieceKinds.Flora), Boulders: Of(PieceKinds.Boulder), Trees: Of(PieceKinds.Tree), PathCells: Of(PieceKinds.Path),
        FluidCells: Of(PieceKinds.Fluid), Houses: Of(PieceKinds.House), Chests: Of(PieceKinds.Chest), Clouds: Of(PieceKinds.Cloud),
        Objects: Of(PieceKinds.Object),
        Owners: Held([.. owners.Distinct()]), Declined: Held(Answers), Builders: Held(TreeBuilders), Makers: Held(ObjectBuilders),
        Stamped: Held(Stamps), Record: owners.Count > 0 ? Log : null, Clipped: Held(Clips),
        Lifted: Lifted.Count > 0 ? Lifted : null, Distances: Held(Distances), Losses: Held(Losses));

    private int Of(string kind) => counts.GetValueOrDefault(kind);

    private static List<T>? Held<T>(List<T> said) => said.Count > 0 ? said : null;
}
