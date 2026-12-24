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
    /// <summary>A stated wall, iron cube, chest, redstone line or kept-clear shape.</summary>
    Structure,
    /// <summary>A column whose surface block a stamp step laid, as the build record says.</summary>
    Built,
    /// <summary>A column a piece of the board stands on: kept for props, open to fluid under and round it.</summary>
    Piece,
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

/// <summary>Which kinds may stand on ground something else holds.</summary>
public static class Overlaps
{
    /// <summary>Whether a piece of <paramref name="kind"/> may stand on a cell <paramref name="held"/> holds.</summary>
    public static bool Share(string kind, ClaimKind held) => (kind, held) is (PieceKinds.Flora, ClaimKind.Fluid) or (PieceKinds.House, ClaimKind.Paving);
}

/// <summary>The dressing pass's view of who holds which cell of ground, read from the build record at each layer's ground.</summary>
public sealed class GroundClaims
{
    private static readonly IReadOnlyDictionary<Column, int> NoGround = new Dictionary<Column, int>();

    /// <summary>A view over <paramref name="record"/> reading each layer's ground at <paramref name="surface"/>, buildings kept <paramref name="clearance"/> blocks apart.</summary>
    public GroundClaims(WorldProvenance record, Func<string, IReadOnlyDictionary<Column, int>?> surface,
                        int clearance = DressingLimits.StructureClearance, IReadOnlySet<PieceId>? drawnPieces = null) =>
        (Record, Surface, Clearance, DrawnPieces) = (record, surface, Math.Max(0, clearance), drawnPieces ?? new HashSet<PieceId>());

    /// <summary>The build record the claims are read from.</summary>
    public WorldProvenance Record { get; }

    /// <summary>Each layer's surface tops, the top surface under the empty name.</summary>
    public Func<string, IReadOnlyDictionary<Column, int>?> Surface { get; }

    /// <summary>The spacing rule round a building: how many blocks past its claim read as held by it.</summary>
    public int Clearance { get; }

    /// <summary>The sketch's pieces, whose claims hold no ground.</summary>
    public IReadOnlySet<PieceId> DrawnPieces { get; }

    /// <summary>The claims as one layer sees them, the top surface where a prop names no layer.</summary>
    public LayerClaims On(string? layer) => new(this, Surface(layer ?? "") ?? NoGround);

    /// <summary>What a claim of <paramref name="kind"/> and <paramref name="part"/> holds its ground as, or null where it stands on the ground.</summary>
    public static ClaimKind? KindOf(string kind, string? part) => kind switch
    {
        PieceKinds.Fluid => ClaimKind.Fluid,
        PieceKinds.Stroke => part == StampParts.Paving ? ClaimKind.Paving : null,
        PieceKinds.House => ClaimKind.Structure,
        PieceKinds.Tree => ClaimKind.Tree,
        PieceKinds.Boulder or PieceKinds.Chest or PieceKinds.Object => ClaimKind.Scatter,
        _ => null,
    };

    /// <summary>One layer's view of the claims.</summary>
    /// <param name="Book">The claims.</param>
    /// <param name="Ground">The layer's surface tops.</param>
    public readonly record struct LayerClaims(GroundClaims Book, IReadOnlyDictionary<Column, int> Ground)
    {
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

        /// <summary>Who holds the ground at a cell: the newest claim on the ground, else over it.</summary>
        public (ClaimKind Kind, string Owner)? HolderAt(int x, int z)
        {
            if (!Ground.TryGetValue((x, z), out var top)) return null;
            var stack = Book.Record.StackAt(x, z);
            (ClaimKind Kind, string Owner)? over = null;
            for (var index = stack.Count - 1; index >= 0; index--)
            {
                var (owner, courses, part) = stack[index];
                if (Book.DrawnPieces.Contains(owner) || KindOf(Book.Record.WordOf(owner), part) is not { } kind) continue;
                if (courses.Contains(top - 1) || courses.Contains(top)) return (kind, owner.Unit);
                if (courses.Highest > top) over ??= (kind, owner.Unit);
            }
            return over;
        }
    }
}
