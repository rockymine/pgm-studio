namespace PgmStudio.Vocabulary;

/// <summary>The rules that hold where code lives and how it is shared: homes, writers, twins and moves.</summary>
public static class CodeShape
{
    public static readonly CheckRule HomeReference = new("homes-reference",
        "A project references only the homes the architecture contract allows it.");
    public static readonly CheckRule HomeFolder = new("homes-folder",
        "A file sits in a folder its project's layout names.");

    public static readonly CheckRule HomeNamespace = new("homes-namespace",
        "A file declares its own project's namespace.");

    public static readonly CheckRule NamespaceFolder = new("homes-namespace-folder",
        "A file of a project held to it declares the namespace of its folder.");

    public static readonly CheckRule MaskFolder = new("homes-mask-folder",
        "A kind of mask stands in the Masks folder of Build.");

    public static readonly CheckRule RecipeFolder = new("homes-recipe-folder",
        "A catalogue row builds in a Recipe and reads in a Site of its own folder.");

    public static readonly CheckRule SetsBlock = new("writers-set-block",
        "A block is set only by the commit.");
    public static readonly CheckRule AppendsStep = new("writers-append-step",
        "A step is appended to the build record only by the commit.");
    public static readonly CheckRule FloorsPoint = new("writers-floor-point",
        "A point coordinate becomes a block through Geom, never by a floor in place.");
    public static readonly CheckRule SweepsClaims = new("writers-sweep-claims",
        "Only the sweeping criteria read every owned block.");
    public static readonly CheckRule SeatsPoint = new("writers-seat-point",
        "Only on foot seats a stated point on the nearest ground.");
    public static readonly CheckRule ReadsBlocks = new("writers-read-blocks",
        "Measures and criteria read blocks, centres, regions and the void through one reader each.");
    public static readonly CheckRule ReadsSketch = new("writers-read-sketch",
        "Only the reader and the authors of a sketch name the sketch document's types.");
    public static readonly CheckRule BuildsStamp = new("writers-build-stamp",
        "A stamp is built only by a recipe in Build's stamping.");
    public static readonly CheckRule MakesImages = new("writers-make-images",
        "The team images of a piece are made only by the reader and the intent.");
    public static readonly CheckRule ImagesOnce = new("writers-images-once",
        "The images of a sketch are made once, by the reader.");
    public static readonly CheckRule OpensSketch = new("writers-open-sketch",
        "The text of a sketch is opened by the reader.");
    public static readonly CheckRule NamesKind = new("writers-name-kind",
        "A measure names no piece kind: the criterion names the piece.");
    public static readonly CheckRule RetiredType = new("words-retired-type",
        "A type name holds none of the words given up for piece: thing, prop and schematic.");
    public static readonly CheckRule AnswerShape = new("words-answer",
        "A refusal, complaint or report is the one finding record of Vocabulary.");
    public static readonly CheckRule BlockNumber = new("words-block-id",
        "A block is named through the Minecraft catalogue, never by its number.");
    public static readonly CheckRule WordsTwice = new("words-twice",
        "A set of three or more words is spelled out in one place.");
    public static readonly CheckRule SymmetryWord = new("words-symmetry",
        "A symmetry mode is spelled as a word only in the lists of modes.");
    public static readonly CheckRule RefusalGround = new("words-refusal",
        "A finding refuses only under a rule whose constant says what the refusal stops: load, finish or read.");
    public static readonly CheckRule ReadsScan = new("writers-read-scan",
        "A route reads the scan only through the feature data accessor.");

    public static readonly CheckRule BlockByHand = new("readings-block",
        "A block of the world is read only by a reading of Measures, or by the scan of a world nobody recorded, which has no record to ask.");
    public static readonly CheckRule HiddenReading = new("readings-hidden",
        "A function of Measures or Criteria that takes the world or the record is public.");

    public static readonly CheckRule Twin = new("twins-body",
        "No two members anywhere in the repository hold the same body.");

    public static readonly CheckRule Copy = new("moves-copy",
        "A change never adds a member whose body still stands in another project.");
    public static readonly CheckRule Move = new("moves-move",
        "A member that leaves one project for another is named in tools/moves.tsv, by itself, its file or its folder.");
    public static readonly CheckRule DebtGrows = new("moves-debt",
        "A change never raises a rule's debt total, nor a project pair's references outside moved files, and a debt list comes new only with its rule.");

    /// <summary>Every rule in the order a report lists them.</summary>
    public static readonly IReadOnlyList<CheckRule> Rules =
        [HomeReference, HomeFolder, HomeNamespace, NamespaceFolder, MaskFolder, RecipeFolder, SetsBlock, AppendsStep, FloorsPoint, SweepsClaims, SeatsPoint, ReadsBlocks, ReadsSketch, BuildsStamp, MakesImages, ImagesOnce, OpensSketch, NamesKind, AnswerShape, BlockNumber, WordsTwice, SymmetryWord, RefusalGround, ReadsScan, BlockByHand, HiddenReading, Twin, Copy, Move, DebtGrows];
}
