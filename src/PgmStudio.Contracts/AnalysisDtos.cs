using System.Text.Json.Serialization;
using PgmStudio.Vocabulary;

namespace PgmStudio.Contracts;

/// <summary>Which ground to count resource blocks over.</summary>
/// <param name="Bounds">The rectangle to search, nested rather than flat — the four corners under
/// <c>bounds</c>, not beside it. Leaving it out reads the whole map, which is the useful default here; one
/// that is present and short of a corner is refused as <c>RQ1</c>.</param>
public sealed record ResourceSearchRequest(Bounds2dDto? Bounds = null);

/// <summary>Which ground to count wool sources over.</summary>
/// <param name="Bounds">The rectangle to search, nested rather than flat — the four corners under
/// <c>bounds</c>, not beside it. Required: a wool count over a whole map answers a question nobody asked, so
/// an absent rectangle is refused as <c>RQ1</c> rather than defaulted.</param>
public sealed record WoolSearchRequest(Bounds2dDto Bounds);

/// <summary>GET /api/map/{slug}/editability — which columns a player may edit, and what makes each one
/// editable, as a grid of digit rows over a bounding box.</summary>
/// <param name="Bbox">The ground the grid covers, in blocks.</param>
/// <param name="Width">Cells across, which is the length of every row.</param>
/// <param name="Height">Cells down, which is how many rows there are.</param>
/// <param name="Zones">The zone each digit stands for, in digit order — <c>rows[z][x]</c> minus
/// <c>'0'</c> indexes into this.</param>
/// <param name="Colors">A swatch per zone, so a heatmap is drawn without the caller inventing one.</param>
/// <param name="Counts">How many cells each zone holds, keyed by zone.</param>
/// <param name="Rows">One string per grid row, each character the digit of that cell's zone.</param>
/// <param name="Findings">What the pass has to say about the result — a component of ground a player can
/// reach and nobody can edit raises <c>EZ1</c>. Empty on a map with nothing to report.</param>
/// <param name="HasY0">Whether the map has column data at all. False means the void could not be read, so
/// the grid is a reading of the rules alone rather than of the rules over the terrain.</param>
public sealed record EditabilityDto(
    Bounds2dDto Bbox, int Width, int Height,
    [property: WordSet(typeof(EditZone))] IReadOnlyList<string> Zones,
    IReadOnlyDictionary<string, string> Colors,
    IReadOnlyDictionary<string, int> Counts, IReadOnlyList<string> Rows,
    IReadOnlyList<Finding> Findings, bool HasY0);

/// <summary>
/// One landmass the world scan decomposed the map into, as <c>GET /map/{slug}/islands</c> answers it —
/// the shared decomposition the Configure tool draws, seats spawns against and fits the canvas to.
///
/// <para><see cref="Id"/> is 1-based and is the id the footprint grid stamps into each cell.
/// <see cref="Bounds"/> is <c>[minX, minZ, maxX, maxZ]</c> in whole blocks with the maxima
/// <b>inclusive</b> — the detector takes them off the cells it found, so a one-cell island has
/// <c>minX == maxX</c> and its centre is <c>(minX + maxX + 1) / 2</c>. <see cref="Polygon"/> is GeoJSON — <c>{type: "Polygon", coordinates:
/// [ring, hole…]}</c> over <c>[x, z]</c> pairs, the map's z in the second ordinate — which is what lets the
/// canvas render an island the same way it renders a drawn shape.</para>
///
/// <para>The order is detection order, and it is load-bearing: the island-sketch shapes are 1:1 with it, so
/// an index into this list names the same landmass on both sides.</para>
/// </summary>
/// <param name="Id">1-based, and the id the footprint grid stamps into each cell.</param>
/// <param name="BlockCount">How many ground blocks the island holds.</param>
/// <param name="Bounds"><c>[minX, minZ, maxX, maxZ]</c> in whole blocks, maxima <b>inclusive</b>.</param>
/// <param name="Polygon">Its outline as GeoJSON, which is what lets the canvas draw an island the way it
/// draws a shape.</param>
public sealed record IslandDto(
    int Id,
    [property: JsonPropertyName("block_count")] int BlockCount,
    IReadOnlyList<int> Bounds,
    GeoPolygonDto Polygon);

/// <summary>A GeoJSON polygon over <c>[x, z]</c> pairs: the outer ring first, then one array per hole.</summary>
/// <param name="Type">Always <c>Polygon</c> — the GeoJSON discriminator, so a mapping library reads this
/// without translation.</param>
/// <param name="Coordinates">The outer ring first, then one array per hole, each a list of <c>[x, z]</c>
/// pairs.</param>
public sealed record GeoPolygonDto(string Type, IReadOnlyList<IReadOnlyList<IReadOnlyList<double>>> Coordinates);

/// <summary>One place the navigability read cares about reaching — a spawn or a wool — and which walkable
/// component it sits in.</summary>
/// <param name="Kind">What the point is: <c>spawn</c> or <c>wool</c>.</param>
/// <param name="Name">The team or the colour, which is how an author knows which one it is.</param>
/// <param name="X">Its east–west position, in blocks.</param>
/// <param name="Z">Its north–south position.</param>
/// <param name="Component">Which connected piece of walkable ground it stands on. Two points sharing a
/// number can walk to each other; two that do not, cannot.</param>
public sealed record NavPointDto(string Kind, string Name, int X, int Z, int Component);
/// <summary><c>For</c> names the team an entry denial cut the point off from, where that is the cause —
/// null where the whole map's navigability fails to reach it, whoever walks.</summary>
/// <param name="Kind">What the point is: <c>spawn</c> or <c>wool</c>.</param>
/// <param name="Name">The team or the colour it belongs to.</param>
/// <param name="For">The team an entry denial cut it off from, where that is the cause — absent where the
/// whole map's navigability fails to reach it, whoever walks.</param>
public sealed record IsolatedPointDto(string Kind, string Name, string? For = null);

/// <summary>GET /api/map/{slug}/traversability — spawn↔wool connectivity over the navigability map.</summary>
/// <param name="Connected">Whether every spawn can walk to every wool it must capture.</param>
/// <param name="ComponentCount">How many separate pieces of walkable ground the points fall into. One is
/// the healthy answer.</param>
/// <param name="Findings">The finding when something is cut off (<c>EX1</c>, naming the places); empty when
/// every spawn and objective is connected.</param>
/// <param name="HaveLayers">Whether the map has scanned column data. False means nothing was measured, not
/// that nothing connects.</param>
/// <param name="Points">Every spawn and wool, with the component it stands in.</param>
/// <param name="Isolated">The points nothing reaches, and why.</param>
public sealed record TraversabilityDto(
    bool Connected, int ComponentCount, IReadOnlyList<PgmStudio.Vocabulary.Finding> Findings, bool HaveLayers,
    IReadOnlyList<NavPointDto> Points, IReadOnlyList<IsolatedPointDto> Isolated);

/// <summary>GET /api/map/{slug}/coverage — where the ground is lived on and where it is dead: the class of
/// every ground cell as digit rows (indexes into <c>Classes</c>), the shares, and the dead patches worth
/// naming, largest first, each with the coordinates to check it in-game.</summary>
/// <param name="Area">How many cells the dead patch covers.</param>
/// <param name="CentroidX">Its middle, east–west — a coordinate to check it at in-game.</param>
/// <param name="CentroidZ">Its middle, north–south.</param>
/// <param name="NearestReachedBlocks">How far it is from the nearest ground a journey does cover. A patch
/// far from everything is dead ground; one right beside a route is a corner nobody turns.</param>
public sealed record CoveragePatchDto(int Area, int CentroidX, int CentroidZ, int NearestReachedBlocks);
/// <summary><c>Traffic</c> is one row per grid row like <c>Rows</c>, each character a base-36 digit giving how
/// many of the <c>Journeys</c> cover that cell (<c>z</c> for 35 or more) — the number the class codes throw
/// away. A cell one journey clips and a cell every journey runs down are both <c>reached</c>, and which of the
/// two a piece of ground is says which way round a hole is preferred. <c>Busiest</c> is the highest count on
/// the board, so a caller can scale without walking the grid.</summary>
/// <param name="Bbox">The ground the grid covers, in blocks.</param>
/// <param name="Width">Cells across, which is the length of every row.</param>
/// <param name="Height">Cells down, which is how many rows there are.</param>
/// <param name="Classes">The verdict each digit stands for, in digit order — <c>rows[z][x]</c> minus
/// <c>'0'</c> indexes into this.</param>
/// <param name="Colors">A swatch per class, so a heatmap is drawn without the caller inventing one.</param>
/// <param name="Rows">One string per grid row, each character the digit of that cell's class.</param>
/// <param name="GroundCells">Ground cells in total.</param>
/// <param name="ReachedCells">Ground cells at least one journey covers.</param>
/// <param name="DecoratedCells">Ground cells the dressing pass put something on.</param>
/// <param name="DeadCells">Ground cells no journey covers and nothing stands on.</param>
/// <param name="DeadShare">Those cells over <paramref name="GroundCells"/>, 0–1.</param>
/// <param name="DeadPatches">The dead patches worth naming, largest first.</param>
/// <param name="UnnamedDeadPatches">How many more there were, below the size worth listing.</param>
/// <param name="HaveRoutes">Whether any journey was walked. False means the shares are about decoration
/// alone.</param>
/// <param name="Traffic">One row per grid row, each character a base-36 digit giving how many journeys
/// cover that cell (<c>z</c> for 35 or more) — the number the class codes throw away.</param>
/// <param name="Journeys">How many journeys were walked, which is what the traffic digits count out
/// of.</param>
/// <param name="Busiest">The highest traffic count on the board, so a caller scales without walking the
/// grid.</param>
/// <param name="Markers">The waypoints the journeys were walked between, each with the kind it is — a class
/// code names what ground is, and which place a cell is is a different question.</param>
public sealed record CoverageDto(
    Bounds2dDto Bbox, int Width, int Height,
    IReadOnlyList<string> Classes, IReadOnlyDictionary<string, string> Colors, IReadOnlyList<string> Rows,
    int GroundCells, int ReachedCells, int DecoratedCells, int DeadCells, double DeadShare,
    IReadOnlyList<CoveragePatchDto> DeadPatches, int UnnamedDeadPatches, bool HaveRoutes,
    IReadOnlyList<string> Traffic, int Journeys, int Busiest,
    IReadOnlyList<CoverageMarkerDto> Markers);

/// <summary>One waypoint a coverage journey started or ended at, at the cell it snapped to.</summary>
/// <param name="Kind">What it is: <c>spawn</c>, <c>wool</c>, <c>destroyable</c>, <c>core</c>, or
/// <c>crossing</c> for a derived seat on a way across the middle.</param>
/// <param name="X">Where it stands, east–west.</param>
/// <param name="Z">Where it stands, north–south.</param>
/// <param name="Color">Its canonical swatch, the same one every picture draws that kind in.</param>
public sealed record CoverageMarkerDto(string Kind, int X, int Z, string Color);

/// <summary>One connected run of cells a read names, with the box to find it in: a run of barrier cells in a
/// <see cref="SlopesDto"/> grid, or a run of columns two builds of a board disagree on.</summary>
/// <param name="Cells">How many cells the run covers.</param>
/// <param name="MinX">Its west edge, in blocks.</param>
/// <param name="MinZ">Its north edge.</param>
/// <param name="MaxX">Its east edge.</param>
/// <param name="MaxZ">Its south edge.</param>
public sealed record CellRunDto(int Cells, int MinX, int MinZ, int MaxX, int MaxZ);

/// <summary>GET /api/map/{slug}/slopes — the worst step to a neighbour per sampled cell, classed <c>0</c>
/// walked, <c>1</c> scrambled, <c>2</c> barrier, the tiers <c>PgmStudio.Minecraft.Movement.Walk</c> prices a step in.</summary>
/// <param name="Bounds">The ground the grid covers, in blocks.</param>
/// <param name="Every">The sample step: cells apart in blocks each grid cell was taken at.</param>
/// <param name="Width">Cells across, which is the length of every row.</param>
/// <param name="Height">Cells down, which is how many rows there are.</param>
/// <param name="Rows">One string per grid row, each character the digit of that cell's class, space where
/// the sampled block has no ground.</param>
/// <param name="Walked">Sampled cells whose worst step is a walk.</param>
/// <param name="Scrambled">Sampled cells whose worst step wants a placed block.</param>
/// <param name="Barrier">Sampled cells whose worst step is a face.</param>
/// <param name="Faces">The barrier runs worth naming, 8-connected over the sampled cells, largest first,
/// capped at twenty.</param>
public sealed record SlopesDto(Bounds2dDto Bounds, int Every, int Width, int Height, IReadOnlyList<string> Rows,
    int Walked, int Scrambled, int Barrier, IReadOnlyList<CellRunDto> Faces);

/// <summary>GET /api/map/{slug}/artefacts — the small-scale artefacts of a built board's ground.</summary>
/// <param name="Columns">How many ground columns were read.</param>
/// <param name="Counts">How many artefacts of each kind were found, every kind named, in the order the read
/// lists them.</param>
/// <param name="Artefacts">The artefacts, kind by kind and largest first, at most <c>limit</c> of them.</param>
public sealed record ArtefactsDto(int Columns, IReadOnlyList<ArtefactCountDto> Counts, IReadOnlyList<ArtefactDto> Artefacts);

/// <summary>How many artefacts of one kind a board holds, and over how many cells.</summary>
/// <param name="Kind">The kind.</param>
/// <param name="Found">How many artefacts of it.</param>
/// <param name="Cells">How many cells they cover.</param>
public sealed record ArtefactCountDto([property: WordSet(typeof(ArtefactKinds))] string Kind, int Found, int Cells);

/// <summary>One artefact of a built ground.</summary>
/// <param name="Kind">What it is.</param>
/// <param name="X">The x of its middle cell.</param>
/// <param name="Y">The y of the top block at its middle cell, as <c>column</c> names it.</param>
/// <param name="Z">The z of its middle cell.</param>
/// <param name="Cells">How many cells it covers; cells of one kind that touch, corners included, are one artefact.</param>
/// <param name="Box">The cells' bounds.</param>
/// <param name="Size">The one number that sizes it: a hole's depth, a lone block's height, a finger or gully's most
/// blocks proud, a straight edge's length in cells, a staircase's tread, a seam's step, 1 for the rest.</param>
/// <param name="LaidBy">The build step that last laid the ground at its middle cell, as the build record names
/// it: <c>shape &lt;id&gt;</c>, <c>modifier &lt;id&gt;</c>, an <c>enclose</c> part, or <c>shapes</c>.</param>
/// <param name="Beside">For a seam, the build step that laid the lower side; null for every other kind.</param>
/// <param name="Covered">Every cell it covers.</param>
public sealed record ArtefactDto([property: WordSet(typeof(ArtefactKinds))] string Kind, int X, int Y, int Z,
    int Cells, Bounds2dDto Box, int Size, string LaidBy, string? Beside, IReadOnlyList<CellDto> Covered);

/// <summary>GET /api/map/{slug}/preflight — the Configure Export phase's checks: what they found wrong, as
/// findings, the validate log, and the export verdict. <c>ExportReady</c> is what the export would answer: false
/// where a gate of the Xml or Walk station refuses. Scoped to intent-authored maps (<c>IntentMap</c> false ⇒ a
/// corpus map with nothing to pre-flight). Carries the traversability result for the connectivity mini-map.</summary>
/// <param name="IntentMap">Whether the map was authored from a stated intent. False is a corpus map, which
/// has nothing to pre-flight.</param>
/// <param name="ExportReady">Whether the export would go through: no gate of the Xml or Walk station refuses.</param>
/// <param name="Findings">What the checks found wrong, each a finding with its rule: every finding of the Xml and
/// Walk stations, placements over the void (<c>EZ5</c>), build areas short of their ground (<c>EZ2</c>) and the
/// wools' teams (<c>OB34</c>, <c>OB35</c>). Empty for a map every check passes.</param>
/// <param name="Log">What the validate pass wrote, line by line.</param>
/// <param name="Traversability">The connectivity read, carried so the mini-map draws without a second
/// call.</param>
/// <param name="BuildZone">The middle build zone measured against the front, or null where the map is not a void
/// map, has no scan of its lowest layer or no build zone near its centre line.</param>
public sealed record PreflightDto(
    bool IntentMap, bool ExportReady,
    IReadOnlyList<PgmStudio.Vocabulary.Finding> Findings, IReadOnlyList<string> Log,
    TraversabilityDto? Traversability, BuildZoneReadDto? BuildZone = null);

/// <summary>A run of blocks on one axis, half-open, as a region's bounds are.</summary>
/// <param name="Min">The first block.</param>
/// <param name="Max">One past the last block.</param>
public sealed record BlockSpanDto(int Min, int Max);

/// <summary>How the two ends of one span stand against another's, in blocks.</summary>
/// <param name="Low">The low end's offset.</param>
/// <param name="High">The high end's offset.</param>
public sealed record AlignmentDto(int Low, int High);

/// <summary>The middle build zone measured against the front between the teams, in world blocks across the axis
/// between them. Measures only: no limit judges them.</summary>
/// <param name="Axis">The axis the front runs along: <c>x</c> or <c>z</c>.</param>
/// <param name="Front">The front the facing coasts offer.</param>
/// <param name="Zone">The middle build zone.</param>
/// <param name="Share">The share of the front's rows the zone covers.</param>
/// <param name="Ends">How the zone's ends stand inside the front's: positive inset, negative overhang.</param>
/// <param name="Island">The widest mid island, where there is one.</param>
/// <param name="IslandEnds">How the zone's ends stand inside the mid island's: positive inset, negative
/// overhang.</param>
/// <param name="LowHalf">The front of the half on the low side of the axis between the teams.</param>
/// <param name="HighHalf">The front of the half on the high side.</param>
/// <param name="Halves">How far the high half's front lies shifted up the axis from the low half's, at each
/// end; null where the teams lie diagonally apart.</param>
/// <param name="Diagonal">Whether the teams' things lie diagonally apart, which sets their halves apart by
/// design.</param>
/// <param name="Joined">Whether ground joins the halves across enough of the front that no zone is needed.</param>
public sealed record BuildZoneReadDto(
    string Axis, BlockSpanDto Front, BlockSpanDto Zone, double Share, AlignmentDto Ends,
    BlockSpanDto? Island, AlignmentDto? IslandEnds,
    BlockSpanDto? LowHalf, BlockSpanDto? HighHalf, AlignmentDto? Halves, bool Diagonal, bool Joined);

/// <summary>What one region is <em>for</em>, derived from what points at it rather than declared on it.</summary>
/// <param name="Category">The editor group it is filed under.</param>
/// <param name="Roles">Every part it plays — a region can be a spawn and a build zone at once.</param>
/// <param name="Subtype">The finer reading where the role has one — a spawn point against a spawn
/// area.</param>
public sealed record RegionFacetDto(string Category, IReadOnlyList<string> Roles, string? Subtype = null);

/// <summary>GET /api/map/{slug}/regions — derived region facets + a category count summary.</summary>
/// <param name="Facets">One entry per region, keyed by id.</param>
/// <param name="CategoryCounts">How many regions each category holds.</param>
public sealed record RegionsDto(
    IReadOnlyDictionary<string, RegionFacetDto> Facets,
    IReadOnlyDictionary<string, int> CategoryCounts);

/// <summary>Whether one declared wool can actually be got hold of, and from what.</summary>
/// <param name="WoolId">The objective this is about.</param>
/// <param name="Color">Its colour.</param>
/// <param name="Obtainable">Whether the world holds any source of it at all.</param>
/// <param name="Repeatable">Whether at least one source refills — a dispenser rather than a pile.</param>
/// <param name="OneTime">Whether at least one source is finite, so taking it wrong ends the match.</param>
/// <param name="Severity">What the verdict is worth — the same word a finding carries.</param>
/// <param name="SourceTypes">What the sources are: <c>block</c>, <c>chest</c>, <c>dispenser</c>.</param>
/// <param name="Message">The verdict in a sentence, with the counts in it.</param>
public sealed record WoolAvailabilityDto(
    string WoolId, string Color, bool Obtainable, bool Repeatable, bool OneTime,
    string Severity, IReadOnlyList<string> SourceTypes, string Message);

/// <summary>GET /api/map/{slug}/wool-availability — per declared wool, is it obtainable?</summary>
/// <param name="Wools">One verdict per declared wool.</param>
/// <param name="HaveLayers">Whether the map has scanned world data. False for an xml-only map, where
/// nothing could be counted.</param>
public sealed record WoolAvailabilityResponseDto(IReadOnlyList<WoolAvailabilityDto> Wools, bool HaveLayers);

/// <summary>One place a wool colour can be got, with the coordinates to check it at.</summary>
/// <param name="Type">What it is: <c>block</c>, <c>chest</c> or <c>dispenser</c>.</param>
/// <param name="Color">The colour it yields.</param>
/// <param name="X">Its block position, east–west.</param>
/// <param name="Y">Its height.</param>
/// <param name="Z">Its north–south position.</param>
/// <param name="Count">How much of it sits there — blocks, or items in the container.</param>
public sealed record WoolSourceDto(string Type, string Color, int X, int Y, int Z, int Count);
/// <summary>Every source of one colour inside the ground that was searched.</summary>
/// <param name="Color">The colour.</param>
/// <param name="Total">How much of it the sources hold between them.</param>
/// <param name="SourceTypes">What kinds of source they are.</param>
/// <param name="Repeatable">Whether at least one refills.</param>
/// <param name="OneTime">Whether at least one is finite.</param>
/// <param name="Sources">Each source, with its coordinates.</param>
public sealed record WoolColorSummaryDto(
    string Color, int Total, IReadOnlyList<string> SourceTypes, bool Repeatable, bool OneTime,
    IReadOnlyList<WoolSourceDto> Sources);

/// <summary>POST /api/map/{slug}/wool-sources — wool colours found inside a drawn rectangle
/// (body: <c>{ bounds: { minX, minZ, maxX, maxZ } }</c>). HaveLayers is false for an xml-only map.</summary>
/// <param name="Colors">One entry per colour found inside the rectangle.</param>
/// <param name="HaveLayers">Whether the map has scanned world data. False for an xml-only map.</param>
public sealed record WoolSourcesResponseDto(IReadOnlyList<WoolColorSummaryDto> Colors, bool HaveLayers);

/// <summary>A colour the world holds that the intent has not declared as an objective — the gap between
/// what was built and what was stated.</summary>
/// <param name="Color">The colour nobody declared.</param>
/// <param name="Total">How much of it the world holds.</param>
/// <param name="SourceTypes">What kinds of source hold it.</param>
public sealed record WoolSuggestionDto(string Color, int Total, IReadOnlyList<string> SourceTypes);

/// <summary>GET /api/map/{slug}/wool-suggestions — wool colours found in the world but not yet
/// declared as objectives.</summary>
/// <param name="Suggestions">One entry per undeclared colour, most of it first.</param>
/// <param name="HaveLayers">Whether the map has scanned world data.</param>
public sealed record WoolSuggestionsResponseDto(IReadOnlyList<WoolSuggestionDto> Suggestions, bool HaveLayers);

/// <summary>One resource block, with the coordinates to check it at.</summary>
/// <param name="Type">Which resource: <c>iron</c>, <c>gold</c>, <c>diamond</c>.</param>
/// <param name="X">Its block position, east–west.</param>
/// <param name="Y">Its height.</param>
/// <param name="Z">Its north–south position.</param>
public sealed record ResourceBlockDto(string Type, int X, int Y, int Z);
/// <summary>Every block of one resource inside the ground that was searched, and how much of it a declared
/// <c>&lt;renewable&gt;</c> already covers.</summary>
/// <param name="Type">Which resource.</param>
/// <param name="Total">How many blocks of it were found.</param>
/// <param name="Renewable">How many of those a declared renewable region covers.</param>
/// <param name="AllRenewable">Whether every one is covered, which is what an auto-config is aiming at.</param>
/// <param name="Sources">Each block, with its coordinates.</param>
public sealed record ResourceTypeSummaryDto(
    string Type, int Total, int Renewable, bool AllRenewable, IReadOnlyList<ResourceBlockDto> Sources);

/// <summary>POST /api/map/{slug}/resources — iron/gold/diamond blocks (optionally inside a drawn rect,
/// body <c>{ bounds?: { minX, minZ, maxX, maxZ } }</c>) + how many a <c>&lt;renewable&gt;</c> already
/// covers, for renewable auto-config. HaveLayers is false for an xml-only map.</summary>
/// <param name="Resources">One entry per resource found.</param>
/// <param name="HaveLayers">Whether the map has scanned world data. False for an xml-only map.</param>
public sealed record ResourceSourcesResponseDto(IReadOnlyList<ResourceTypeSummaryDto> Resources, bool HaveLayers);

/// <summary>POST /api/map/{slug}/sketch/dressing — what the dressing pass would place, run against the posted
/// layout and stopped before anything is written. The same pass the export runs, so a prop's claim here is the
/// claim it will make.
///
/// <para>A keep-out is computed against what a prop <em>claims</em>, and a stroke's claim is decided by its
/// style, its coverage and its seed — none of which can be reasoned about from the document. Guessing it and
/// correcting by drive-read-move is how a board ends up tuned to the wrong distances in both directions. So a
/// candidate site is looked up on <see cref="Claims"/> rather than tried: it names the same class the pass
/// would answer, cell by cell, before an author places anything at all.</para></summary>
/// <param name="Props">Every prop that landed something, one entry per orbit image.</param>
/// <param name="Declines">Every prop that did not land, as the <c>DR-*</c> finding it draws.</param>
/// <param name="ClaimedCells">How many columns the pass claimed in total — the mask a keep-out is measured
/// against, as one number.</param>
/// <param name="Claims">Every cell of the board, classed as a digit row — what claims it, what keeps it clear,
/// or that it is free.</param>
public sealed record DressingRunDto(
    IReadOnlyList<DressingPropDto> Props,
    IReadOnlyList<Vocabulary.Finding> Declines,
    int ClaimedCells,
    ClaimRasterDto Claims);

/// <summary>One prop as the pass placed it.</summary>
/// <param name="Kind">What it is: <c>stroke</c>, <c>fluid</c>, <c>tree</c>, <c>boulder</c>, <c>flora</c>, <c>chest</c> or a
/// stamped building's own kind.</param>
/// <param name="Id">The id the author gave it.</param>
/// <param name="Image">Which image of the symmetry orbit this is — 0 is the authored one.</param>
/// <param name="Layer">Whether the pass placed it (<c>prop</c>) or built it (<c>structure</c>).</param>
/// <param name="Cells">How many columns it covers.</param>
/// <param name="X">Where it rests, east–west: the first column it claimed.</param>
/// <param name="Z">The same, north–south.</param>
/// <param name="Y">The top of that column in the world this pass just built — the height the prop resolved
/// to, read off the world rather than re-derived from the document.</param>
/// <param name="Covered">The columns it covers, up to a hundred of them, so a keep-out can be measured
/// against the claim rather than against a guess at the band.</param>
public sealed record DressingPropDto(
    string Kind, string Id, int Image, string Layer, int Cells, int X, int Z, int Y,
    IReadOnlyList<CellDto> Covered);

/// <summary>What the dressing pass would say about every cell of the board, as digit rows over its bounding
/// box — classed against the same claims and keep-outs <see cref="DressingRunDto.Props"/> and
/// <see cref="DressingRunDto.Declines"/> already carry, so a caller reads where the next prop would land
/// rather than trying it and reading the decline.</summary>
/// <param name="Bounds">The board's own extent — the bounding box of every cell it has ground on.</param>
/// <param name="Width">Cells across, the length of every row.</param>
/// <param name="Height">Cells down, how many rows there are.</param>
/// <param name="Classes">The class each digit stands for, in digit order — <c>rows[z][x]</c> at
/// <c>'0'</c>–<c>'9'</c> indexes into this directly, and <c>'a'</c>/<c>'b'</c> at <c>10</c>/<c>11</c>.</param>
/// <param name="Rows">One string per grid row, each character the digit of that cell's class, or a space where
/// the board has no ground at all.</param>
public sealed record ClaimRasterDto(
    Bounds2dDto Bounds, int Width, int Height, IReadOnlyList<string> Classes, IReadOnlyList<string> Rows);

/// <summary>One rule that turned an anchor away, and how many anchors it turned away — what a board with no
/// room for a prop is short of, rather than only that it is short.</summary>
/// <param name="Rule">The rule id the dressing pass would decline under: <c>DR-CLAIM</c>, <c>DR-KEEP</c>,
/// <c>DR-ROAD</c>, <c>DR-SITE</c>, <c>DR-SLOPE</c>, <c>DR-PASS</c> or <c>OB19</c>.</param>
/// <param name="Cells">How many anchors it refused.</param>
public sealed record SeatRefusalDto(string Rule, int Cells);

/// <summary>Where a prop of a kind and a footprint may stand (<c>POST /api/map/{slug}/sketch/seats</c>) — the
/// dressing pass's own seat rules run forwards over every cell of the board, instead of backwards over one
/// guess.</summary>
/// <param name="Bounds">The ground the mask covers, in blocks.</param>
/// <param name="Width">Cells across, the length of every row.</param>
/// <param name="Height">Cells down, how many rows there are.</param>
/// <param name="Kind">Whose rules were run.</param>
/// <param name="Standoff">The blocks that kind keeps from a route — its own, not a knob.</param>
/// <param name="FootprintWidth">The box asked about, across.</param>
/// <param name="FootprintDepth">The box asked about, down.</param>
/// <param name="Rows">One string per row: <c>1</c> where the footprint seats with its minimum corner on that
/// cell, <c>0</c> where it does not, a space where the cell itself is off the board.</param>
/// <param name="Seats">How many cells answer <c>1</c>.</param>
/// <param name="Refused">Why the rest did not, largest first.</param>
/// <param name="Unasked">The decline rules the pass still asks of a seat this answers <c>1</c> — for a
/// building <c>DR-CROSS</c> and <c>DR-WAY</c>, which walk the board's routes and waypoints with the footprint
/// taken out. Empty for every other kind.</param>
/// <param name="SlopeLimit">For a building, the rise across its footprint <c>DR-SLOPE</c> refused from — the
/// style's wall courses plus its roof's rise.</param>
public sealed record SeatsDto(
    Bounds2dDto Bounds, int Width, int Height, string Kind, int Standoff,
    int FootprintWidth, int FootprintDepth, IReadOnlyList<string> Rows, int Seats,
    IReadOnlyList<SeatRefusalDto> Refused, IReadOnlyList<string> Unasked, int? SlopeLimit);
