using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;
namespace PgmStudio.Build.Dressing;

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
    /// <summary>The columns a seated tree's blocks stand in, which no prop after the trees takes.</summary>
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
public readonly record struct Claimant(string Kind, bool Wades = false, bool EdgeOnRoutes = false);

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
                        int clearance = DressingLimits.StructureClearance, IReadOnlySet<PieceId>? things = null) =>
        (Record, Surface, Clearance, Things) = (record, surface, Math.Max(0, clearance), things ?? new HashSet<PieceId>());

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
        PieceKinds.Stroke => part == StampParts.Paving ? ClaimKind.Paving : null,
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
