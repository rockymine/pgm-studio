using System.Text.Json.Serialization;
using PgmStudio.Vocabulary;
namespace PgmStudio.Contracts;

/// <summary>The wire form of a composed board's canonical versioned request descriptor — a browse card's
/// identity. It names a board of the composed-board library, which the server makes a map of from these fields,
/// so a card never has to carry the board's documents.</summary>
/// <param name="Players">Players per team, 6–47. The size band it falls in picks the board, and the count
/// labels it.</param>
/// <param name="Teams">2 or 4.</param>
/// <param name="Symmetry">The board's symmetry: <c>rot_180</c>, <c>mirror_x</c> or <c>mirror_z</c> for two
/// teams, and <c>rot_90</c> for four, which take no other.</param>
/// <param name="Cell">Blocks per proxy cell — the plan grid's scale.</param>
/// <param name="Seed">Drives every random draw the composer makes, so the same seed under the same composer
/// version reproduces the same board.</param>
/// <param name="ComposerVersion">Which composer built it. A card composed by an older one reproduces a
/// different board from the same seed.</param>
/// <param name="Schema">The descriptor's own shape version, so a stored descriptor written before these
/// fields changed still reads.</param>
public sealed record ComposeRequestDto(
    int Players,
    int Teams,
    string Symmetry,
    int Cell,
    ulong Seed,
    string ComposerVersion,
    int Schema);

/// <summary>One criterion a composed board fails.</summary>
/// <param name="Criterion">The criterion's name.</param>
/// <param name="Rule">The rule it cites, to ask <c>GET /api/rules</c> about; absent where the criterion has none.</param>
/// <param name="Says">What was read, in words.</param>
public sealed record BoardComplaintDto(string Criterion,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Rule, string Says);

/// <summary>A board's structural read — the sieve/bucket vocabulary as display tokens: the sorted wool
/// forms, the hub body form, and the frontline form (<c>none</c> when the unit has no frontline).
/// The tokens double as the card badges and the filter values.</summary>
/// <param name="Wools">The wool forms the unit built, sorted.</param>
/// <param name="Hub">The hub body's form.</param>
/// <param name="Frontline">The frontline's form, or <c>none</c> where the unit has no frontline.</param>
public sealed record StructureSummaryDto(
    IReadOnlyList<string> Wools,
    string Hub,
    string Frontline);

/// <summary>What one kind of box spent, summed over every box of that kind in the team unit.
/// <paramref name="Boxes"/> is how many there were (two wools read as one row of two).
///
/// <para>The two numbers are different currencies and both are needed. <paramref name="FootprintCells"/> is
/// the box rectangle — fixed when the box is seated; <paramref name="LandCells"/> is the walkable terrain
/// inside it — what the fill actually spends. A donut has a large footprint and modest land, because the
/// enclosed hole is footprint it never spends, so either number alone misreads the shape.</para></summary>
/// <param name="Kind">Which kind of box — a spawn, a wool, the hub, the frontline, the mid.</param>
/// <param name="Boxes">How many there were (two wools read as one row of two).</param>
/// <param name="LandCells">The walkable terrain inside them, which is what the fill actually spends.</param>
/// <param name="FootprintCells">The box rectangles, which are fixed once the boxes are seated.</param>
public sealed record BoxSpendDto(string Kind, int Boxes, int LandCells, int FootprintCells);

/// <summary>Land built against land allowed, in cells — the one question asked of the team unit and of the
/// shared mid alike.</summary>
/// <param name="Cells">The walkable terrain actually built: the distinct cells its pieces cover.</param>
/// <param name="BudgetCells">What it was allowed to spend.</param>
public sealed record LandAgainstBudgetDto(int Cells, double BudgetCells);

/// <summary>What a composed board spent against the band it was built to, in cells, converted from the
/// blocks² the envelope works in so a caller never has to guess the cell size.
///
/// <para>The band's land buys two things and the card reports both. <paramref name="Unit"/> is <b>per team
/// unit</b>, because the board is the unit fanned, and it is what the spend gate holds.
/// <paramref name="Mid"/> is the crossing's own stones, counted <b>once for the board</b> — both units gave
/// up the same share for it and both teams stand on it, so halving it between them would describe ground
/// neither of them has.</para></summary>
/// <param name="Band">The size band the budget came from.</param>
/// <param name="Unit">The team unit's land against the unit's own budget.</param>
/// <param name="Mid">The mid stones' land against the mid's share.</param>
/// <param name="FootprintCells">The rectangles the unit seated in total. Larger than its land wherever a
/// body has a hole in it.</param>
/// <param name="ByKind">The unit's breakdown, largest-land first. Both currencies here are per-box
/// footprints — a box does not know what its body left standing until it is filled.</param>
public sealed record LandSpendDto(
    [property: WordSet(typeof(SizeBands))] string Band,
    LandAgainstBudgetDto Unit,
    LandAgainstBudgetDto Mid,
    int FootprintCells,
    IReadOnlyList<BoxSpendDto> ByKind);

/// <summary>One card in the browse feed.</summary>
/// <param name="Descriptor">The values that reproduce the board.</param>
/// <param name="WoolCount">How many wools a team has.</param>
/// <param name="Structure">The forms it has, as the filters name them.</param>
/// <param name="Complaints">The criteria it fails, or null until judged.</param>
/// <param name="Svg">The board picture, ready to inject.</param>
/// <param name="Spend">Its land against the budget, or null.</param>
public sealed record ComposeCard(
    ComposeRequestDto Descriptor,
    int WoolCount,
    StructureSummaryDto Structure,
    IReadOnlyList<BoardComplaintDto>? Complaints,
    string Svg,
    LandSpendDto? Spend = null);

/// <summary>What the structural vocabulary turned up over every board the library holds for a size band and
/// symmetry, counted <b>before</b> the filters so a filter never hides the alternatives it is filtering
/// against. <paramref name="Boards"/> is how many boards the counts are drawn from.
///
/// <para>This is what makes a filter chip say something. Which forms a band produces is not a constant — it
/// rides on the box sizes the land budget buys, so a small board never reaches the wide hub forms at all — and
/// a token missing from the whole library is the answer "these settings do not make one".</para></summary>
/// <param name="Boards">How many boards the counts are drawn from — held, not matched.</param>
/// <param name="Wools">How often each wool form turned up.</param>
/// <param name="Hubs">How often each hub form turned up.</param>
/// <param name="Frontlines">How often each frontline form turned up.</param>
public sealed record ObservedForms(
    int Boards,
    IReadOnlyDictionary<string, int> Wools,
    IReadOnlyDictionary<string, int> Hubs,
    IReadOnlyDictionary<string, int> Frontlines);

/// <summary>A page of the board library.</summary>
/// <param name="Cards">The boards on this page, fewest complaints first.</param>
/// <param name="Next">The position to ask from for the next page.</param>
/// <param name="End">Whether this page reaches the last matching board.</param>
/// <param name="Matching">How many boards the filters match.</param>
/// <param name="Observed">The forms counted before the filters, or null.</param>
public sealed record ComposePage(
    IReadOnlyList<ComposeCard> Cards,
    int Next,
    bool End,
    int Matching,
    ObservedForms? Observed = null);
