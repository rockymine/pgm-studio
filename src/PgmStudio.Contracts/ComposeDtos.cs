using System.Text.Json.Serialization;
using PgmStudio.Vocabulary;
namespace PgmStudio.Contracts;

/// <summary>A browse card's identity: the request descriptor naming one map of the composed-map library.</summary>
/// <param name="Players">Players per team, 6 to 47, which picks the size band.</param>
/// <param name="Teams">2 or 4.</param>
/// <param name="Symmetry"><c>rot_180</c>, <c>mirror_x</c> or <c>mirror_z</c>; <c>rot_90</c> for four teams.</param>
/// <param name="Cell">Blocks per proxy cell of the plan grid.</param>
/// <param name="Seed">Drives every random draw; same seed and version, same map.</param>
/// <param name="ComposerVersion">The composer that built it; another reproduces another map.</param>
/// <param name="Schema">The descriptor's own shape version.</param>
public sealed record ComposeRequestDto(
    int Players,
    int Teams,
    string Symmetry,
    int Cell,
    ulong Seed,
    string ComposerVersion,
    int Schema);

/// <summary>A map's structural read as display tokens, used as card badges and filter values.</summary>
/// <param name="Wools">The wool forms the unit built, sorted.</param>
/// <param name="Hub">The hub body's form.</param>
/// <param name="Frontline">The frontline's form, or <c>none</c> without a frontline.</param>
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

/// <summary>What a composed map spent against its size band, in cells.</summary>
/// <param name="Band">The size band the budget came from.</param>
/// <param name="Unit">One team unit's land against its budget, which the spend gate holds.</param>
/// <param name="Mid">The mid stones' land, counted once per map.</param>
/// <param name="FootprintCells">The unit's seated rectangles in total, holes included.</param>
/// <param name="ByKind">The unit's footprints by box kind, largest land first.</param>
public sealed record LandSpendDto(
    [property: WordSet(typeof(SizeBands))] string Band,
    LandAgainstBudgetDto Unit,
    LandAgainstBudgetDto Mid,
    int FootprintCells,
    IReadOnlyList<BoxSpendDto> ByKind);

/// <summary>One card in the browse feed.</summary>
/// <param name="Descriptor">The values that reproduce the map.</param>
/// <param name="WoolCount">How many wools a team has.</param>
/// <param name="Structure">The forms it has, as the filters name them.</param>
/// <param name="Complaints">The criteria it fails, or null until judged.</param>
/// <param name="Svg">The map picture, ready to inject.</param>
/// <param name="Spend">Its land against the budget, or null.</param>
public sealed record ComposeCard(
    ComposeRequestDto Descriptor,
    int WoolCount,
    StructureSummaryDto Structure,
    IReadOnlyList<Finding>? Complaints,
    string Svg,
    LandSpendDto? Spend = null);

/// <summary>The forms over every map the library holds for a band and symmetry, before filters.</summary>
/// <param name="Boards">How many maps the counts are drawn from.</param>
/// <param name="Wools">How often each wool form turned up.</param>
/// <param name="Hubs">How often each hub form turned up.</param>
/// <param name="Frontlines">How often each frontline form turned up.</param>
public sealed record ObservedForms(
    int Boards,
    IReadOnlyDictionary<string, int> Wools,
    IReadOnlyDictionary<string, int> Hubs,
    IReadOnlyDictionary<string, int> Frontlines);

/// <summary>A page of the map library.</summary>
/// <param name="Cards">The maps on this page, fewest complaints first.</param>
/// <param name="Next">The position to ask from for the next page.</param>
/// <param name="End">Whether this page reaches the last matching map.</param>
/// <param name="Matching">How many maps the filters match.</param>
/// <param name="Observed">The forms counted before the filters, or null.</param>
public sealed record ComposePage(
    IReadOnlyList<ComposeCard> Cards,
    int Next,
    bool End,
    int Matching,
    ObservedForms? Observed = null);
