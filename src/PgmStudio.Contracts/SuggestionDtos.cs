using System.Text.Json.Serialization;
using PgmStudio.Vocabulary;

namespace PgmStudio.Contracts;

/// <summary>
/// One monument the scan thinks is there (<c>GET /map/{slug}/monument-suggestions</c>), highest confidence
/// first — a proposal for an author to confirm, never a decision.
///
/// <para><see cref="X"/>/<see cref="Y"/>/<see cref="Z"/> is the <b>air</b> block the wool is placed into, not
/// the pedestal under it: what the author confirms is where the monument goes, and the pedestal is the
/// evidence it was found by. <see cref="Source"/> says which evidence carried it — a <c>sign</c> naming the
/// colour, an <c>armorstand</c>, or bare <c>geometry</c> — and <see cref="Color"/> is the wool colour
/// inferred from it, absent where nothing named one.</para>
/// </summary>
/// <param name="Sign">Where the naming sign stands, when a sign is what found it.</param>
/// <param name="Evidence">The reasoning in the detector's own words, for an author deciding whether to trust
/// a low confidence.</param>
/// <param name="X">Where the monument block would stand, east–west.</param>
/// <param name="Y">Its height.</param>
/// <param name="Z">Its north–south position.</param>
/// <param name="Color">The wool colour the detector read it as, or absent where it could not tell.</param>
/// <param name="Confidence">How strongly, 0–1.</param>
/// <param name="Source">What found it — a sign, a pedestal, a shape.</param>
/// <param name="PedestalId">The block the monument stands on.</param>
/// <param name="PedestalData">That block's variant nibble.</param>
public sealed record MonumentSuggestionDto(
    int X, int Y, int Z,
    string? Color,
    double Confidence,
    string Source,
    [property: JsonPropertyName("pedestal_id")] int PedestalId,
    [property: JsonPropertyName("pedestal_data")] int PedestalData,
    SignPositionDto? Sign,
    string? Evidence);

/// <summary>Where a monument's naming sign stands.</summary>
/// <param name="X">Its block position, east–west.</param>
/// <param name="Y">Its height.</param>
/// <param name="Z">Its north–south position.</param>
public sealed record SignPositionDto(int X, int Y, int Z);

/// <summary>
/// The cores the scan found, and what a new one is made of if the author adds their own
/// (<c>GET /map/{slug}/core-suggestions</c>).
///
/// <para><see cref="Defaults"/> is answered beside the detections rather than restated in the client, so the
/// one definition of what a core is — <c>ObjectiveDefaults</c> — is not copied into the editor.</para>
/// </summary>
/// <param name="Defaults">What a core the author adds by hand would be.</param>
/// <param name="Cores">The casings the scan found, each read off the world rather than defaulted.</param>
public sealed record CoreSuggestionsDto(
    CoreDefaultsDto Defaults,
    IReadOnlyList<CoreSuggestionDto> Cores);

/// <summary>What a core is when nobody has said otherwise: the lava inside it, how far it floats and how far
/// that lava may fall before the core counts as leaked. The casing follows from the interior rather than
/// being stated beside it.</summary>
/// <param name="Lava">The lava's footprint, in blocks.</param>
/// <param name="LavaHeight">How many courses of it stand inside the casing.</param>
/// <param name="Float">How far above the ground it stands. A core resting on the ground cannot leak.</param>
/// <param name="Leak">How far its lava must fall to count as leaked.</param>
public sealed record CoreDefaultsDto(int Lava, int LavaHeight, int Float, int Leak);

/// <summary>
/// One detected core casing. <see cref="Size"/> and <see cref="Height"/> are read off the box that was
/// actually found rather than taken from the defaults, so confirming a suggestion states the structure
/// standing in the world instead of the generator's idea of one.
/// </summary>
/// <param name="Lava">How many lava blocks the casing holds — the measure of whether it is a real core or a
/// shell someone never filled.</param>
/// <param name="Box">The block volume the casing occupies, for checking it in-game.</param>
/// <param name="Size">The casing's width and depth, read off the box that was found.</param>
/// <param name="Height">Its height, likewise read rather than defaulted.</param>
/// <param name="Shell">How thick its wall is.</param>
/// <param name="Float">How far above the ground it stands.</param>
/// <param name="OpenTop">Whether it is uncapped, its lava flush with the rim.</param>
public sealed record CoreSuggestionDto(
    SuggestedBoxDto Box,
    int Size,
    int Height,
    int Shell,
    int Float,
    bool OpenTop,
    int Lava);

/// <summary>A detected casing's block volume, as a PGM cuboid states it: min inclusive, max one past the last
/// block.</summary>
/// <param name="MinX">Its west edge, the first block.</param>
/// <param name="MinY">Its floor, the first block.</param>
/// <param name="MinZ">Its north edge, the first block.</param>
/// <param name="MaxX">One past its east edge.</param>
/// <param name="MaxY">One past its ceiling.</param>
/// <param name="MaxZ">One past its south edge.</param>
public sealed record SuggestedBoxDto(int MinX, int MinY, int MinZ, int MaxX, int MaxY, int MaxZ);

/// <summary>The destroyables the ingest scan proposed for a map, and the defaults a hand-placed one takes.
/// </summary>
/// <param name="Defaults">What a destroyable placed by hand starts as. A suggestion says what is in the
/// world; it cannot say what the author wants stamped, and the client cannot reach the generator's own
/// numbers.</param>
/// <param name="Destroyables">The proposals, most convincing first.</param>
public sealed record DestroyableSuggestionsDto(
    DestroyableDefaultsDto Defaults,
    IReadOnlyList<DestroyableSuggestionDto> Destroyables);

/// <summary>The generator's own starting knobs for a destroyable: its style, what it is built of, and how
/// far it floats over the ground solved under its anchor.</summary>
/// <param name="Style">The shape a hand-placed destroyable starts as, as <c>DestroyableStyles</c> spells
/// it.</param>
/// <param name="Materials">What it starts built of — a PGM material match, so the goal is these blocks
/// rather than the region holding them.</param>
/// <param name="Float">Blocks of air between the ground solved under the anchor's column and the structure's
/// underside.</param>
/// <param name="StyleOptions">The style vocabulary, default first — what a picker offers. The words travel
/// as data rather than as a marked word set, because both vocabularies live in <c>Domain</c>, which the wire
/// contracts do not reference, and a second copy of them here is exactly the drift the marking exists to
/// prevent.</param>
/// <param name="MaterialOptions">The material vocabulary, default first. Four, because those are the four
/// the stamper builds and the four the corpus uses.</param>
public sealed record DestroyableDefaultsDto(
    string Style,
    string Materials,
    int Float,
    IReadOnlyList<string> StyleOptions,
    IReadOnlyList<string> MaterialOptions);

/// <summary>One proposed destroyable: the mass in the world, and why it was proposed.</summary>
/// <param name="Box">The connected mass's block box — the goal's blocks, never a region around them.</param>
/// <param name="Materials">What it is made of, as the authoring vocabulary spells it.</param>
/// <param name="Blocks">How many blocks the mass holds.</param>
/// <param name="SameNearby">Same-material blocks within ten, excluding the mass. Low is the signal: a goal is
/// placed once and decoration repeats.</param>
/// <param name="Elevation">Blocks above the median terrain of the ring around it.</param>
public sealed record DestroyableSuggestionDto(
    SuggestedBoxDto Box, string Materials, int Blocks, int SameNearby, int Elevation);

/// <summary>
/// The banners the scan found, and what a King of the Flag flag is where the author states nothing
/// (<c>GET /map/{slug}/flag-suggestions</c>). PGM loads a flag only where a banner stands at its starting post,
/// so each banner is a place a flag could start.
/// </summary>
/// <param name="Defaults">What a flag the author adds is when they state nothing else.</param>
/// <param name="Banners">Every banner the scan found, lowest first.</param>
public sealed record FlagSuggestionsDto(FlagDefaultsDto Defaults, IReadOnlyList<FlagSuggestionDto> Banners);

/// <summary>What a King of the Flag flag is when nobody has said otherwise.</summary>
/// <param name="PointsRate">What holding it pays, per second.</param>
/// <param name="Carrier">What carrying it does to the carrier.</param>
/// <param name="CarrierHearts">The hearts a lowered carrier keeps.</param>
/// <param name="ScoreLimit">The score the match ends at.</param>
public sealed record FlagDefaultsDto(
    double PointsRate,
    [property: WordSet(typeof(FlagCarriers))] string Carrier,
    int CarrierHearts,
    int ScoreLimit);

/// <summary>One banner standing in the scanned world.</summary>
/// <param name="X">The block it is in.</param>
/// <param name="Y">The block it is in.</param>
/// <param name="Z">The block it is in.</param>
/// <param name="Wall">Whether it hangs on a wall rather than standing on the ground.</param>
/// <param name="Yaw">Which way it faces, in degrees — what a post standing here takes as its facing.</param>
/// <param name="Color">Its base dye, which a flag left uncoloured takes as its colour.</param>
/// <param name="Patterns">Its patterns, as <c>pattern:dye</c> pairs in the order they are laid.</param>
public sealed record FlagSuggestionDto(
    int X, int Y, int Z, bool Wall, double Yaw,
    [property: WordSet(typeof(WoolColors))] string Color,
    IReadOnlyList<string> Patterns);

