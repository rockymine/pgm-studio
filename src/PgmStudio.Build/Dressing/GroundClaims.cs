using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;
namespace PgmStudio.Build.Dressing;

/// <summary>The dressing pass's own rules — where a prop may stand, what it may take from the ground and what
/// it may be made of — served by <c>GET /api/rules</c> from the docstrings here the way every gate family's
/// are.</summary>
public static class DressingRules
{
    /// <summary>A tree stands less than 3 blocks from a road, or a boulder rests on a road deeper than the outer
    /// ring of its footprint.</summary>
    /// <remarks>Move the tree in <c>dressing.props</c> until it is at least 3 blocks from the road. Move the
    /// boulder in <c>dressing.props</c> until no more than the outer ring of its footprint is on the
    /// road.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, RuleConcern.Terrain)]
    public const string RoadStandoff = "DR-ROAD";

    /// <summary>The passage along a side of a building or group of buildings is less than 8 blocks wide, and the
    /// side is not against the coast.</summary>
    /// <remarks>Either move the building in <c>dressing.props</c> until the passage along each side is at least 8
    /// blocks wide, or add a shape to <c>shapes</c> that widens the ground along the side.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Structure, RuleConcern.Feature, RuleConcern.Terrain)]
    public const string PassAround = "DR-PASS";

    /// <summary>A building or group of buildings touches the coast on two facing sides.</summary>
    /// <remarks>Move the building in <c>dressing.props</c> until the passage along one of the two sides is at
    /// least 8 blocks wide.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Structure, RuleConcern.Feature, RuleConcern.Terrain)]
    public const string SpansTheLand = "DR-SPAN";

    /// <summary>The passage's width in blocks — <see cref="PassAround"/>'s one number.</summary>
    public const int PassAroundWidth = 8;

    /// <summary>A building overlaps a road and leaves the road in more separate runs than before, where cells of
    /// road 2 blocks apart or less are one run.</summary>
    /// <remarks>Either move the building in <c>dressing.props</c> off the road, or change the <c>points</c> of the
    /// road in <c>dressing.props</c> until the road ends at the building.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Structure, RuleConcern.Feature, RuleConcern.Terrain)]
    public const string RouteCrossed = "DR-CROSS";

    /// <summary>A stroke overlaps a building inside the outer ring of the building's footprint.</summary>
    /// <remarks>Either move the building in <c>dressing.props</c> off the stroke, or change the <c>points</c> of the
    /// stroke in <c>dressing.props</c> until the stroke ends at the outer ring of the building.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Structure, RuleConcern.Feature)]
    public const string StrokeInBuilding = "DR-INSIDE";

    /// <summary>An end of a road's line is not on an objective, a spawn, a building, a cave mouth or another
    /// road, and not at the edge of the ground beside the void.</summary>
    /// <remarks>Change the <c>points</c> of the road in <c>dressing.props</c> until each end is on an objective, a
    /// spawn, a building, a cave mouth or another road, or at the edge of the ground beside the void.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Feature, RuleConcern.Objective, RuleConcern.Spawn)]
    public const string RoadEnd = "DR-END";

    /// <summary>How far apart two paved cells may lie and still be one run of road, in blocks. A stroke's own
    /// coverage leaves cells out — a worn road is holes by design — and the question here is whether the road
    /// carries on past the building, not whether its paving is unbroken.</summary>
    public const int RouteRunGap = 2;

    /// <summary>A building leaves no walking route between two waypoints, or makes the walking distance between
    /// them more than 10 blocks longer.</summary>
    /// <remarks>Either move the building in <c>dressing.props</c> off the route the finding names, or add a shape
    /// to <c>shapes</c> that opens another route around it.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.Structure, RuleConcern.Feature, RuleConcern.Terrain)]
    public const string WayThrough = "DR-WAY";

    /// <summary>A building's footprint is less than 5 blocks across its shorter side.</summary>
    /// <remarks>Change the <c>corners</c> of a wing in <c>wings</c> until the footprint is at least 5 blocks across
    /// its shorter side.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Structure)]
    public const string FootprintFloor = "DR-SIZE";

    /// <summary>The footprint minimum in blocks — <see cref="FootprintFloor"/>'s one number.</summary>
    public const int FootprintMin = 5;

    /// <summary>A prop overlaps kept clear ground.</summary>
    /// <remarks>Either move the prop in <c>dressing.props</c> until it no longer overlaps kept clear ground, or
    /// move the spawn, wool room or structure that keeps the ground clear.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, RuleConcern.Spawn, RuleConcern.Objective)]
    public const string KeptClear = "DR-KEEP";

    /// <summary>A prop overlaps the claim of a fluid, a road, a building, or a boulder or chest placed before
    /// it.</summary>
    /// <remarks>Either move the prop in <c>dressing.props</c> until it no longer overlaps the claim, or move the
    /// fluid, road, building, boulder or chest that holds the claim in <c>dressing.props</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, RuleConcern.Terrain)]
    public const string GroundTaken = "DR-CLAIM";

    /// <summary>A block of a tree overlaps a block of another tree, or the two blocks touch by a face. Two blocks
    /// that meet only at an edge or a corner pass.</summary>
    /// <remarks>Move one of the two trees in <c>dressing.props</c> until no block of it is on or beside a block of
    /// the other by a face.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature)]
    public const string TreesTouch = "DR-TOUCH";

    /// <summary>The spacing rule round a building: how many blocks round what it stamps stay clear of every later prop.</summary>
    public const int StructureClearance = 1;

    /// <summary>The spacing rule round what the map keeps clear: how many blocks around it stay free of props.</summary>
    public const int KeptClearDistance = 2;

    /// <summary>A prop has no ground under a cell it rests on, in any symmetry copy.</summary>
    /// <remarks>Either move the prop in <c>dressing.props</c> until every cell it rests on has ground under it, or
    /// add a shape to <c>shapes</c> that covers the cell.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Feature, RuleConcern.Terrain)]
    public const string NoGround = "DR-SITE";

    /// <summary>The rise of the ground across a building's footprint is at least the height of its walls plus 2
    /// blocks for each block of pitch.</summary>
    /// <remarks>Either move the building in <c>dressing.props</c> onto ground that rises less than the building's
    /// height, or add a Level modifier under the footprint to <c>modifiers</c>.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Structure, RuleConcern.Feature, RuleConcern.Terrain)]
    public const string SiteNotLevel = "DR-SLOPE";

    /// <summary>The ground dug out of a building's footprint is more than 3 blocks deep at one column.</summary>
    /// <remarks>Either move the building in <c>dressing.props</c> onto ground beside the lowest column of its
    /// footprint, or add a Level modifier under the footprint to <c>modifiers</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Structure, RuleConcern.Feature, RuleConcern.Terrain)]
    public const string SiteDug = "DR-DIG";

    /// <summary>The deepest carve at any one column a building's seat may make in silence, in blocks —
    /// <see cref="SiteDug"/>'s one number. Up to it a house settles into a slope; past it the house is
    /// probably submerged (author).</summary>
    public const int SettleDepth = 3;

    /// <summary>A prop names a layer that does not have any ground.</summary>
    /// <remarks>Either set the <c>layer</c> of the prop in <c>dressing.props</c> to the <c>id</c> of an entry in
    /// <c>layers</c> that has ground, or set the <c>layer</c> of the prop to <c>null</c>.</remarks>
    [Rule(RuleCategory.Unknown, RuleConcern.Feature, RuleConcern.Terrain)]
    public const string NoSuchLayer = "DR-LAYER";

    /// <summary>A building or a boulder lacks a block of its stamp, another prop has 8 or more blocks
    /// cut off or half or more inside something standing, or a cloud has a block inside one.</summary>
    /// <remarks>Either move the prop in <c>dressing.props</c> farther from what it reaches into, or change the
    /// <c>style</c> of the prop to one with a smaller <c>height</c> or <c>size</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Structure, RuleConcern.Feature, RuleConcern.Terrain)]
    public const string PropCut = "DR-CUT";

    /// <summary>A cloud or an objective marker has a block at or under the map's build ceiling.</summary>
    /// <remarks>Set the <c>y</c> of the cloud in <c>dressing.props</c> to more than the build ceiling.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, RuleConcern.World)]
    public const string UnderCeiling = "DR-SKY";

    /// <summary>How many of a prop's blocks the clip has to cut off from its own footing before
    /// <see cref="PropCut"/> is raised. Under it what came away is a leaf or two and reads as foliage; at it
    /// and over it a viewer sees a piece of the prop standing in the air.</summary>
    public const int ClipSevered = 8;

    /// <summary>A fluid touches a column of ground that has air at the fluid's level.</summary>
    /// <remarks>Either change the <c>points</c> of the fluid in <c>dressing.props</c> until it covers the ground
    /// dug beside it, or set the <c>level</c> of a basin to the lowest ground along its outline.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, RuleConcern.Terrain, RuleConcern.World)]
    public const string DryEdge = "DR-DRY";

    /// <summary>A vine in a copied tree has no block behind one of its sides.</summary>
    /// <remarks>Set the data of the vine in the <c>body</c> of the recipe in <c>dressing.styles</c> to the one side
    /// that has a block behind it.</remarks>
    [Rule(RuleCategory.Malformed, RuleConcern.Feature, RuleConcern.Material)]
    public const string UnheldFace = "DR-FACE";

    /// <summary>A request to save a copied tree has no cut record.</summary>
    /// <remarks>Either send the request again with <c>form</c> set to <c>template</c>, or send the request again
    /// with <c>cut</c> set to where and when the tree was cut.</remarks>
    [Rule(RuleCategory.Malformed, RuleConcern.Request, RuleConcern.Feature)]
    public const string UncutCopy = "DR-COPY";

    /// <summary>The ground a fluid cuts away above its level is more than its stated depth in height.</summary>
    /// <remarks>Either move the fluid in <c>dressing.props</c> onto ground that is already level, or set the
    /// <c>level</c> of the fluid to the height of the ground it should cover.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, RuleConcern.Terrain, RuleConcern.World)]
    public const string SteepBank = "DR-BANK";

    /// <summary>A fluid overlaps kept clear ground that stands no lower than the fluid level.</summary>
    /// <remarks>Either move the fluid in <c>dressing.props</c> until it no longer overlaps kept clear ground, or
    /// set the <c>level</c> of the fluid to a height above the kept clear ground.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, RuleConcern.Terrain, RuleConcern.World)]
    public const string HeldDry = "DR-HELD";

    /// <summary>A boulder has no tone family apart from those of the ground under it.</summary>
    /// <remarks>Change the <c>rock</c> of the boulder's recipe in <c>dressing.styles</c> to a material with a tone
    /// family that the ground under it does not have.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, RuleConcern.Material, RuleConcern.Terrain)]
    public const string BoulderInTheGroundsTone = "DR-TONE";

    /// <summary>The slope under a boulder is at least the angle at which its palette paints a face, or 30 degrees
    /// where the palette has no band stack by slope, or more than 45 degrees.</summary>
    /// <remarks>Move the boulder in <c>dressing.props</c> until the slope under it is less than both 45 degrees
    /// and the angle at which the palette paints a face.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, RuleConcern.Terrain, RuleConcern.World)]
    public const string BoulderOnAFace = "DR-STEEP";

    /// <summary>The ground under the trunk of a tree is not soil.</summary>
    /// <remarks>Either move the tree in <c>dressing.props</c> onto soil, or change the <c>surface</c> of the
    /// palette under it in <c>themes</c> to a <c>banded</c> material whose first band is soil.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Feature, RuleConcern.Material, RuleConcern.Terrain)]
    public const string TreeOnBareGround = "DR-ROOT";

    /// <summary>A field of a prop or recipe in the decoration document is not a value the studio can
    /// read.</summary>
    /// <remarks>Set the field the finding names to a value of the form it takes.</remarks>
    [Rule(RuleCategory.Malformed, RuleConcern.Request, RuleConcern.Feature)]
    public const string UnreadableField = "DR-DOC";

    /// <summary>How much of a prop the clip has to block before <see cref="PropCut"/> is raised on the share
    /// alone. A rock tucked against a wall is flattened along it and measures about a third, which is a rock;
    /// half of the body or more inside something already standing is not the prop the author placed, whether or
    /// not anything came away from its feet.</summary>
    public const double ClipBlockedShare = 0.5;
}

/// <summary>Why a cell is kept clear of everything the dressing pass places — the answer a decline names, so
/// a dropped prop says <em>what</em> stopped it rather than only that something did. The sibling of
/// <see cref="ClaimKind"/>: that says what another prop took, this says what the map itself is holding.</summary>
public enum KeepOut
{
    /// <summary>A spawn point, or the protection area authored around it.</summary>
    Spawn,
    /// <summary>A wool room, its spawn or one of its monuments.</summary>
    WoolRoom,
    /// <summary>A structure the map stated: a room floor, an iron cube, a wall, a redstone line, or a sketch
    /// shape that marked itself kept clear — a town wall, a crop bed, a well's rim.</summary>
    Structure,
    /// <summary>A column whose surface block a stamp step laid, as the build record says.</summary>
    Built,
    /// <summary>A column a thing of the board stands on: kept for props, open to fluid under and round it.</summary>
    Thing,
    /// <summary>A cell within the spacing of a built column: kept for props, open to fluid.</summary>
    Beside,
    /// <summary>The lane in front of a spawn room's door or a wool room's entry — the ground players walk out
    /// through, which is part of what the door is for.</summary>
    Approach,
}

/// <summary>What kind of thing claimed a cell of ground during the dressing pass. The kind is what lets one
/// rule differ by claimant where the rules genuinely differ: a building collides with a fluid and with another
/// building but never with a road (a road is meant to run to its porch), and a prop's standoff is stated
/// against the road rather than against everything.</summary>
public enum ClaimKind
{
    /// <summary>A fluid's bed and beach — carved ground nothing else may take.</summary>
    Fluid,
    /// <summary>The paved cells of a stroke that claims its ground. The one kind a building ignores, and the
    /// one a standoff measures to.</summary>
    Paving,
    /// <summary>A raised building's stamped footprint.</summary>
    Structure,
    /// <summary>A seated boulder's or chest's cells — each an exclusion for the props after it.</summary>
    Scatter,
    /// <summary>The columns a seated tree's blocks stand in — an exclusion for every prop after it but another
    /// tree, which is tested against the tree's blocks instead (<see cref="TreeClaims"/>).</summary>
    Tree,
}

/// <summary>What a claimant does on a cell something already holds: shares it, is refused softly, or is refused.</summary>
public enum Overlap
{
    /// <summary>The two may stand on one cell.</summary>
    Shares,
    /// <summary>The claimant is refused under <see cref="DressingRules.GroundTaken"/>, which the rule policy may soften.</summary>
    Taken,
    /// <summary>The claimant is refused.</summary>
    Refused,
}

/// <summary>A thing asking for ground: its prop kind and what it states about where it may stand.</summary>
/// <param name="Kind">The prop kind word.</param>
/// <param name="Wades">Whether it may stand in a fluid.</param>
/// <param name="EdgeOnRoutes">Whether its edge may rest on paving.</param>
/// <param name="ApartByBlock">Whether another tree is judged by its blocks.</param>
public readonly record struct Claimant(string Kind, bool Wades = false, bool EdgeOnRoutes = false, bool ApartByBlock = false);

/// <summary>Who may stand on what another thing claims: the rows, first match wins, and every other overlap refused.</summary>
public static class Overlaps
{
    /// <summary>One allowed or softened overlap: the held kind, which claimants it covers, and the answer.</summary>
    /// <param name="Held">What holds the cell.</param>
    /// <param name="Covers">Whether the row speaks for a claimant.</param>
    /// <param name="Answer">The overlap the row grants.</param>
    public readonly record struct Row(ClaimKind Held, Func<Claimant, bool> Covers, Overlap Answer);

    /// <summary>The rows in the order they are asked.</summary>
    public static readonly IReadOnlyList<Row> Rows =
    [
        new(ClaimKind.Fluid, claimant => claimant.Wades, Overlap.Shares),
        new(ClaimKind.Fluid, claimant => claimant.Kind == PieceKinds.Flora, Overlap.Shares),
        new(ClaimKind.Paving, claimant => claimant.Kind == PieceKinds.House, Overlap.Shares),
        new(ClaimKind.Paving, claimant => claimant.EdgeOnRoutes, Overlap.Shares),
        new(ClaimKind.Tree, claimant => claimant.ApartByBlock, Overlap.Shares),
        new(ClaimKind.Paving, _ => true, Overlap.Taken),
    ];

    /// <summary>What <paramref name="claimant"/> does on a cell <paramref name="held"/> holds.</summary>
    public static Overlap Of(Claimant claimant, ClaimKind held)
    {
        foreach (var row in Rows)
            if (row.Held == held && row.Covers(claimant)) return row.Answer;
        return Overlap.Refused;
    }
}

/// <summary>The dressing pass's view of who holds which cell of ground, read from the build record at each layer's ground.</summary>
public sealed class GroundClaims
{
    private static readonly IReadOnlyDictionary<(int X, int Z), int> NoGround = new Dictionary<(int X, int Z), int>();

    /// <summary>A view over <paramref name="record"/> reading each layer's ground at <paramref name="surface"/>, buildings kept <paramref name="clearance"/> blocks apart.</summary>
    public GroundClaims(WorldProvenance record, Func<string, IReadOnlyDictionary<(int X, int Z), int>?> surface,
                        int clearance = DressingRules.StructureClearance, IReadOnlySet<PieceId>? things = null) =>
        (Record, Surface, Clearance, Things) = (record, surface, Math.Max(0, clearance), things ?? new HashSet<PieceId>());

    /// <summary>The part name of a stroke's blocks where the stroke claims its ground.</summary>
    public const string Paving = "paving";

    /// <summary>The build record the claims are read from.</summary>
    public WorldProvenance Record { get; }

    /// <summary>Each layer's surface tops, the top surface under the empty name.</summary>
    public Func<string, IReadOnlyDictionary<(int X, int Z), int>?> Surface { get; }

    /// <summary>The spacing rule round a building: how many blocks past its claim read as held by it.</summary>
    public int Clearance { get; }

    /// <summary>The sketch's things, whose claims hold no ground.</summary>
    public IReadOnlySet<PieceId> Things { get; }

    /// <summary>The claims as one layer sees them, for one thing asking, the top surface where a prop names no layer.</summary>
    public LayerClaims On(string? layer, string kind, string unit, string? part = null) =>
        new(this, layer ?? "", kind, unit, part, Surface(layer ?? "") ?? NoGround, []);

    /// <summary>What a claim of <paramref name="kind"/> and <paramref name="part"/> holds its ground as, or null where it stands on the ground.</summary>
    public static ClaimKind? KindOf(string kind, string? part) => kind switch
    {
        PieceKinds.Fluid => ClaimKind.Fluid,
        PieceKinds.Stroke => part == Paving ? ClaimKind.Paving : null,
        PieceKinds.House => ClaimKind.Structure,
        PieceKinds.Tree => ClaimKind.Tree,
        PieceKinds.Boulder or PieceKinds.Chest or PieceKinds.Schematic => ClaimKind.Scatter,
        _ => null,
    };

    /// <summary>One layer's view of the claims, with the verbs bound to the layer and the thing asking.</summary>
    /// <param name="Book">The claims.</param>
    /// <param name="Layer">The layer the asking thing rests on.</param>
    /// <param name="Kind">The asking thing's kind word.</param>
    /// <param name="Unit">The asking thing's id.</param>
    /// <param name="Part">The part the asking thing claims its blocks as.</param>
    /// <param name="Ground">The layer's surface tops.</param>
    /// <param name="Own">The cells the asking thing holds before its claims land.</param>
    public readonly record struct LayerClaims(GroundClaims Book, string Layer, string Kind, string Unit, string? Part,
                                              IReadOnlyDictionary<(int X, int Z), int> Ground, HashSet<(int X, int Z)> Own)
    {
        /// <summary>The asking thing's authored piece.</summary>
        public PieceId Piece => new(Kind, Unit, 0);

        /// <summary>Hold this cell for the asking thing where nothing holds it.</summary>
        public void Claim(int x, int z)
        {
            if (At(x, z) is null) Take(x, z);
        }

        /// <summary>Hold this cell for the asking thing whatever held it, as a building takes the paving it stands on.</summary>
        public void Take(int x, int z) => Own.Add((x, z));

        /// <summary>Hold a cell nothing or a fluid holds, as a rock standing in the water does.</summary>
        public void ClaimThroughFluid(int x, int z)
        {
            if (At(x, z) is null or { Kind: ClaimKind.Fluid }) Take(x, z);
        }

        /// <summary>What holds the cell: its holder, else a building within the clearance, else null.</summary>
        public (ClaimKind Kind, string Owner)? At(int x, int z)
        {
            if (HolderAt(x, z) is { } held) return held;
            if (Book.Clearance == 0) return null;
            var claims = this;
            string? near = null;
            new Column(x, z).NearestWithin(Book.Clearance, column =>
            {
                if (claims.HolderAt(column.X, column.Z) is not { Kind: ClaimKind.Structure } house) return false;
                near = house.Owner;
                return true;
            });
            return near is null ? null : (ClaimKind.Structure, near);
        }

        /// <summary>Whether anything holds the cell.</summary>
        public bool Holds(int x, int z) => At(x, z) is not null;

        /// <summary>Whether exactly <paramref name="kind"/> holds the cell.</summary>
        public bool HoldsKind(int x, int z, ClaimKind kind) => At(x, z) is { } held && held.Kind == kind;

        /// <summary>The nearest cell of <paramref name="kind"/> strictly nearer than <paramref name="standoff"/> blocks (Chebyshev), or null.</summary>
        public (int X, int Z)? NearerThan(int x, int z, ClaimKind kind, int standoff)
        {
            if (standoff <= 0) return null;
            var claims = this;
            return new Column(x, z).NearestWithin(standoff - 1, column =>
                claims.HolderAt(column.X, column.Z) is { } held && held.Kind == kind) is { } found
                ? (found.X, found.Z) : null;
        }

        /// <summary>Who holds the ground at a cell: the asking thing, else the newest claim on the ground, else over it.</summary>
        public (ClaimKind Kind, string Owner)? HolderAt(int x, int z)
        {
            if (Own.Contains((x, z)) && KindOf(Kind, Part) is { } own) return (own, Unit);
            if (!Ground.TryGetValue((x, z), out var top)) return null;
            var stack = Book.Record.StackAt(x, z);
            (ClaimKind Kind, string Owner)? over = null;
            for (var index = stack.Count - 1; index >= 0; index--)
            {
                var (owner, courses, part) = stack[index];
                if (Book.Things.Contains(owner) || KindOf(owner.Kind, part) is not { } kind) continue;
                if (courses.Contains(top - 1) || courses.Contains(top)) return (kind, owner.Unit);
                if (courses.Highest > top) over ??= (kind, owner.Unit);
            }
            return over;
        }
    }
}
