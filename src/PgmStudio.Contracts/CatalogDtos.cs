namespace PgmStudio.Contracts;

/// <summary>One catalog card: a shape the pipeline can build, its parameters and how far it gets.</summary>
/// <param name="Id">What the catalog names the card by.</param>
/// <param name="Kind">Which slot of a map the shape fills.</param>
/// <param name="Family">The emitter family it comes from.</param>
/// <param name="BoxW">The box it needs, in cells across.</param>
/// <param name="BoxH">The box it needs, in cells down.</param>
/// <param name="LaneWidth">The corridor width it was drawn at.</param>
/// <param name="Tier"><c>in-mix</c> (sampled), <c>reachable</c> (accepted) or <c>emitter-only</c> (direct call).</param>
/// <param name="Knobs">What was set, such as <c>flipped</c> or <c>attach 4</c>.</param>
/// <param name="Note">Why the shape has its tier; absent for <c>in-mix</c>.</param>
/// <param name="Svg">The card picture, ready to inject.</param>
public sealed record CatalogShapeDto(
    string Id,
    string Kind,
    string Family,
    string Tier,
    int BoxW,
    int BoxH,
    int LaneWidth,
    IReadOnlyList<string> Knobs,
    string? Note,
    string Svg);

/// <summary>The catalog as one page — it is a bounded set, so there is no cursor. <paramref name="ByTier"/>
/// and <paramref name="ByFamily"/> count the <b>whole</b> catalog, not the filtered slice, so a chip can say
/// what it would show before it is picked and a filter never hides what it filters against (the same rule the
/// browse feed's observed census follows).</summary>
/// <param name="Shapes">The cards this request matched.</param>
/// <param name="Total">How many the whole catalog holds.</param>
/// <param name="ByTier">How many the whole catalog holds per tier — the <b>whole</b> catalog, not the
/// filtered slice, so a chip says what it would show before it is picked.</param>
/// <param name="ByFamily">How many the whole catalog holds per family.</param>
/// <param name="ByKind">How many the whole catalog holds per kind.</param>
public sealed record CatalogPage(
    IReadOnlyList<CatalogShapeDto> Shapes,
    int Total,
    IReadOnlyDictionary<string, int> ByTier,
    IReadOnlyDictionary<string, int> ByFamily,
    IReadOnlyDictionary<string, int> ByKind);
