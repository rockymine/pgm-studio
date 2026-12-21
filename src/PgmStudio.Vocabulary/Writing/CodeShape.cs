namespace PgmStudio.Vocabulary;

/// <summary>The rules that hold where code lives and how it is shared: homes, writers, twins and moves.</summary>
public static class CodeShape
{
    public static readonly CheckRule HomeReference = new("homes-reference",
        "A project references only the homes the architecture contract allows it.");
    public static readonly CheckRule HomeFolder = new("homes-folder",
        "A file sits in a folder its project's layout names.");

    public static readonly CheckRule SetsBlock = new("writers-set-block",
        "A block is set only by the code that writes the world.");
    public static readonly CheckRule HouseScratch = new("writers-house-scratch",
        "The house builders write only into a recorded scratch world.");
    public static readonly CheckRule FloorsPoint = new("writers-floor-point",
        "A point coordinate becomes a block through Geom, never by a floor in place.");
    public static readonly CheckRule SweepsClaims = new("writers-sweep-claims",
        "Only the sweeping criteria read every claim.");
    public static readonly CheckRule SeatsPoint = new("writers-seat-point",
        "Only on foot seats a stated point on the nearest ground.");
    public static readonly CheckRule ReadsBlocks = new("writers-read-blocks",
        "Measures and criteria read blocks, centres, regions and the void through one reader each.");
    public static readonly CheckRule ReadsScan = new("writers-read-scan",
        "A route reads the scan only through the feature data accessor.");

    public static readonly CheckRule Twin = new("twins-body",
        "No two members anywhere in the repository hold the same body.");

    public static readonly CheckRule Copy = new("moves-copy",
        "A change never adds a member whose body still stands in another project.");
    public static readonly CheckRule Move = new("moves-move",
        "A member that leaves one project for another is named in tools/moves.tsv.");
    public static readonly CheckRule DebtGrows = new("moves-debt",
        "A change never raises a rule's debt total, and a debt list comes new only with its rule.");

    /// <summary>Every rule in the order a report lists them.</summary>
    public static readonly IReadOnlyList<CheckRule> Rules =
        [HomeReference, HomeFolder, SetsBlock, HouseScratch, FloorsPoint, SweepsClaims, SeatsPoint, ReadsBlocks, ReadsScan, Twin, Copy, Move, DebtGrows];
}
