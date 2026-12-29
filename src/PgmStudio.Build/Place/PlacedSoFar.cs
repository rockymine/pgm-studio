using PgmStudio.Criteria;
using PgmStudio.Measures;
using PgmStudio.Build.Recipes.Trees;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Place;

/// <summary>What the operations of placed pieces have placed so far, and the answers that go with it.</summary>
public sealed class PlacedSoFar
{
    private readonly List<PieceId> owners = [];
    private readonly Dictionary<string, int> counts = new(StringComparer.Ordinal);
    private readonly Lazy<WayThrough?> ways;

    /// <summary>Nothing placed yet on the ground <paramref name="site"/> reads.</summary>
    public PlacedSoFar(BuildSite site)
    {
        Site = site;
        ways = new(site.Ways);
        Answers.AddRange(PieceAnswers.Stranded(site));
        foreach (var drawn in site.Log.Steps.Select(step => step.Piece).Distinct().Where(piece => site.Ground.DrawnPieceIds?.Contains(piece.At(0)) == true))
        {
            var counting = PlacementRules.For(drawn.Kind, null, drawn.Unit, null, site.Lines);
            foreach (var row in counting.Replaced) Lifted.Add((drawn, row));
            Stated(drawn, counting);
            unjudged.Add((drawn, counting));
        }
    }

    private readonly List<(PieceId Piece, CountingLines Counting)> unjudged = [];

    /// <summary>Asks the masks of the map's lines of every drawn piece, once everything is built.</summary>
    public void JudgeDrawn()
    {
        foreach (var (drawn, counting) in unjudged) Judge(drawn, counting);
        unjudged.Clear();
    }

    private void Judge(PieceId drawn, CountingLines counting)
    {
        var masked = counting.Masked.Where(line => line != PlacementRules.SteepGround)
            .Select(line => new PlacementRuleJson { Id = line.Id, For = line.For, Masks = line.Masks, Parts = line.Parts, Verdict = PlacementRules.Complaint }).ToList();
        var blocks = Log.BlocksOf(drawn);
        if (masked.Count == 0 || blocks.Count == 0) return;
        var lowest = Subject.FootCourse(blocks.Values.Select(courses => courses.Lowest));
        var foot = blocks.Where(column => column.Value.Contains(lowest)).Select(column => column.Key).ToList();
        var (masks, highest) = (new AskedMasks(masked, Site.Terrain.Ground, Site.Around), blocks.Values.Max(courses => courses.Highest) + 1);
        Answers.AddRange(masks.Complaints(foot, drawn, lowest, highest, false));
    }

    /// <summary>The site the pieces are placed in.</summary>
    public BuildSite Site { get; }

    /// <summary>The world the pieces are placed in.</summary>
    public VoxelWorld World => Site.World;

    /// <summary>The log their blocks are committed to.</summary>
    public WorldProvenance Log => Site.Log;

    /// <summary>What the placing says of the pieces.</summary>
    public List<Finding> Answers { get; } = [];

    /// <summary>The paved cells of each road copy laid so far, by the road's id.</summary>
    public List<(PieceId Piece, IReadOnlyList<Column> Cells)> Roads { get; } = [];

    /// <summary>Every block of each building, boulder and object placed.</summary>
    public List<StatedPiece> Stamps { get; } = [];

    /// <summary>Every block of a piece that did not land.</summary>
    public List<PieceClip> Clips { get; } = [];

    /// <summary>Who built the copied trees that stand.</summary>
    public List<string> TreeBuilders { get; } = [];

    /// <summary>Who built the other stated recipes that stand.</summary>
    public List<string> ObjectBuilders { get; } = [];

    /// <summary>The studio rows a line of the map takes off a piece.</summary>
    public HashSet<(PieceId Piece, string Row)> Lifted { get; } = [];

    /// <summary>The pieces laid on a stated course.</summary>
    public HashSet<PieceId> Aloft { get; } = [];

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
            if (piece.Settings is IPointPlacement { Course: not null }) Aloft.Add(piece.Id);
            Stated(piece.Id, counting);
        }
    }

    private void Stated(PieceId piece, CountingLines counting)
    {
        Distances.AddRange(counting.Own.Select(row => new StatedDistance(piece, row.Name, row.Against!, (int)row.Limits[0].Low!.Value, row.Verdict == Severity.Decline)));
        Losses.AddRange(counting.Losses.Select(line => line with { Piece = piece }));
    }

    /// <summary>The ways between the board's waypoints, or null on ground without any.</summary>
    public WayThrough? Ways => ways.Value;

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
        Lifted: Lifted.Count > 0 ? Lifted : null, Aloft: Aloft.Count > 0 ? Aloft : null, Distances: Held(Distances), Losses: Held(Losses));

    private int Of(string kind) => counts.GetValueOrDefault(kind);

    private static List<T>? Held<T>(List<T> said) => said.Count > 0 ? said : null;
}

/// <summary>One block of a piece that did not land, with the block the piece wanted and the block that stood there.</summary>
/// <param name="Owner">The piece image that wanted the block.</param>
/// <param name="X">The block's x.</param>
/// <param name="Y">The block's course.</param>
/// <param name="Z">The block's z.</param>
/// <param name="Wanted">The block id the piece states there.</param>
/// <param name="Stood">The block id that stood there when the piece was placed.</param>
public sealed record PieceClip(PieceId Owner, int X, int Y, int Z, int Wanted, int Stood);

/// <summary>What one dressing pass placed and declined, counted per orbit image, with what it placed read from the build record.</summary>
public readonly record struct DressingPlacement(
    int Plants = 0, int Boulders = 0, int Trees = 0, int PathCells = 0, int FluidCells = 0, int Houses = 0,
    int Chests = 0, int Clouds = 0, int Objects = 0,
    IReadOnlyList<PieceId>? Owners = null, IReadOnlyList<Finding>? Declined = null,
    IReadOnlyList<string>? Builders = null,
    IReadOnlyList<string>? Makers = null, IReadOnlyList<StatedPiece>? Stamped = null, WorldProvenance? Record = null,
    IReadOnlyList<PieceClip>? Clipped = null, IReadOnlySet<(PieceId Piece, string Row)>? Lifted = null, IReadOnlySet<PieceId>? Aloft = null,
    IReadOnlyList<StatedDistance>? Distances = null, IReadOnlyList<StatedLoss>? Losses = null)
{
    /// <summary>Every block of a piece that did not land.</summary>
    public IReadOnlyList<PieceClip> Clips => Clipped ?? [];

    /// <summary>Every building, boulder and object placed, with every block of each.</summary>
    public IReadOnlyList<StatedPiece> WholeStamps => Stamped ?? [];

    /// <summary>Every tree placed, with the blocks it owns.</summary>
    public IReadOnlyList<TreeOutline> TreeOutlines =>
        Record is not { } record || Owners is not { } owners ? []
        : [.. owners.Where(owner => owner.Kind == PieceKinds.Tree).Select(tree => new TreeOutline(tree,
            [.. record.BlocksOf(tree).OrderBy(column => column.Key.X).ThenBy(column => column.Key.Z)
                .SelectMany(column => column.Value.Courses().Select(y => (column.Key.X, y, column.Key.Z)))]))
            .Where(tree => tree.Blocks.Count > 0)];

    /// <summary>Who built the copied trees that stand.</summary>
    public IReadOnlyList<string> TreeBuilders => Builders ?? [];

    /// <summary>Who built the other stated recipes that stand.</summary>
    public IReadOnlyList<string> ObjectBuilders => Makers ?? [];

    /// <summary>Everything placed, each with the columns it owns.</summary>
    public IReadOnlyList<(PieceId Piece, IReadOnlyList<Column> Cells)> Placements =>
        Record is { } record && Owners is { } owners ? record.ColumnsOf(owners) : [];

    /// <summary>What the placing says of its pieces, declined ones and complaints alike.</summary>
    public IReadOnlyList<Finding> Declines => Declined ?? [];

    /// <summary>The columns of each building placed.</summary>
    public IEnumerable<(PieceId Piece, IReadOnlyList<Column> Cells)> Structures =>
        Placements.Where(placed => placed.Piece.Built);
}
