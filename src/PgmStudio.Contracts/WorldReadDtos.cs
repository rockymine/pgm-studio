using System.Text.Json.Serialization;
using PgmStudio.Vocabulary;

namespace PgmStudio.Contracts;

/// <summary>One station of <c>GET /api/map/{slug}/transect</c>, every height one course over the block it stands on, where a player's feet are.</summary>
/// <param name="X">The cell's x.</param>
/// <param name="Z">The cell's z.</param>
/// <param name="Ground">The height over what is left of the ground, null over void.</param>
/// <param name="Surface">The height over the storey a player stands on.</param>
/// <param name="Fluid">The height over the highest water or lava, null for none.</param>
/// <param name="Top">The height over the column's highest block of any kind.</param>
/// <param name="Standing">The piece stood on, or <c>storey</c>, or null.</param>
/// <param name="Difference">The signed height difference in <see cref="Surface"/> from the station before, or null.</param>
/// <param name="Word">One of <c>walk</c>, <c>drop</c>, <c>fall</c>, <c>climb</c>, <c>void</c>.</param>
public sealed record TransectStationDto(int X, int Z, int? Ground, int? Surface, int? Fluid, int? Top,
    string? Standing, int? Difference, string Word);

/// <summary>One claim found within reach of a walked line, at the first cell it was met.</summary>
/// <param name="Kind">The kind of its piece, such as <c>house</c>.</param>
/// <param name="Unit">Which authored piece this is an image of.</param>
/// <param name="Image">Which orbit image this is, 0 for the authored unit itself.</param>
/// <param name="X">Where it was met.</param>
/// <param name="Z">Where it was met.</param>
public sealed record TransectNeighbourDto(string Kind, string Unit, int Image, int X, int Z);

/// <summary>A polyline walked block by block (<c>GET /api/map/{slug}/transect</c>).</summary>
/// <param name="Stations">Every station, in the order walked.</param>
/// <param name="Up">Stations higher than the one before.</param>
/// <param name="Down">Stations lower than the one before.</param>
/// <param name="GreatestDifference">The largest difference either way, in blocks.</param>
/// <param name="Climbs">Stations reached by climbing.</param>
/// <param name="Drops">Stations reached by a drop without damage.</param>
/// <param name="Falls">Stations reached by a fall with damage.</param>
/// <param name="Events">Every station past a walk, as a sentence.</param>
/// <param name="Beside">Every claim within the asked reach of a station.</param>
public sealed record TransectDto(IReadOnlyList<TransectStationDto> Stations, int Up, int Down,
    int GreatestDifference, int Climbs, int Drops, int Falls, IReadOnlyList<string> Events,
    IReadOnlyList<TransectNeighbourDto> Beside);

/// <summary>One station of a path's centreline (<c>GET /api/map/{slug}/path</c>).</summary>
/// <param name="X">The cell's x.</param>
/// <param name="Z">The cell's z.</param>
/// <param name="Ground">Where a player's feet are, one over the block, null over void.</param>
/// <param name="Paved">Whether the paving was laid on this cell.</param>
/// <param name="Material">The block stood on, as <c>id:data name</c>, null over void.</param>
/// <param name="Difference">The signed height difference from the station before, or null.</param>
/// <param name="Word">Its word, as a transect's station says it.</param>
public sealed record PathStationDto(
    int X, int Z, int? Ground, bool Paved, string? Material, int? Difference, string Word);

/// <summary>One surface block a road is paved with.</summary>
/// <param name="Material">The block, as <c>id:data name</c>.</param>
/// <param name="Cells">How many of its paved stations carry it.</param>
public sealed record PathRunDto(string Material, int Cells);

/// <summary>A stretch of a road the paving does not reach.</summary>
/// <param name="FromX">Where the gap starts.</param>
/// <param name="FromZ">Where the gap starts.</param>
/// <param name="ToX">Where it ends.</param>
/// <param name="ToZ">Where it ends.</param>
/// <param name="Cells">How many stations long it is.</param>
public sealed record PathGapDto(int FromX, int FromZ, int ToX, int ToZ, int Cells);

/// <summary>A path walked down its centreline (<c>GET /api/map/{slug}/path?id=</c>).</summary>
/// <param name="Id">The id of the paint rule.</param>
/// <param name="Image">Which orbit image was walked.</param>
/// <param name="Images">How many the orbit has.</param>
/// <param name="Stations">Every block of the centreline, in order.</param>
/// <param name="Paved">How many of them the paving reaches.</param>
/// <param name="Up">Stations higher than the one before.</param>
/// <param name="Down">Stations lower than the one before.</param>
/// <param name="GreatestDifference">The largest difference either way, in blocks.</param>
/// <param name="Events">Every station past a walk, in order.</param>
/// <param name="Materials">What the road is paved with, most first.</param>
/// <param name="MaterialRuns">Unbroken runs of one material in the paving.</param>
/// <param name="Gaps">Where the paving does not reach.</param>
public sealed record PathReadDto(
    string Id, int Image, int Images, IReadOnlyList<PathStationDto> Stations, int Paved,
    int Up, int Down, int GreatestDifference, IReadOnlyList<string> Events,
    IReadOnlyList<PathRunDto> Materials, int MaterialRuns, IReadOnlyList<PathGapDto> Gaps);

/// <summary>One step of a walked route that leaves a walk, or crosses a stated wall.</summary>
/// <param name="X">The cell the step lands on, east to west.</param>
/// <param name="Z">The same, north to south.</param>
/// <param name="Difference">The signed height from the place before.</param>
/// <param name="Word"><c>climb</c>, <c>drop</c>, <c>fall</c>, or <c>wall</c> on a stated wall.</param>
public sealed record WalkStepDto(int X, int Z, int Difference, string Word);

/// <summary>One piece standing within a stated distance of a route.</summary>
/// <param name="Kind">What stands there, such as a tree, house or goal.</param>
/// <param name="Unit">The claim's own identity.</param>
/// <param name="Image">Which image of its orbit this is.</param>
/// <param name="X">The first cell it was met at, east to west.</param>
/// <param name="Z">The same, north to south.</param>
/// <param name="Distance">The distance from that cell to the route, in cells.</param>
public sealed record WalkNeighbourDto(string Kind, string Unit, int Image, int X, int Z, int Distance);

/// <summary>What one walk over a built board answers.</summary>
/// <param name="Reachable">Whether there is a way at all.</param>
/// <param name="Distance">How far it is in blocks, as walked.</param>
/// <param name="Blocks">Blocks placed to climb and bridge the void.</param>
/// <param name="Falls">Falls over the free height on the way.</param>
/// <param name="GreatestFall">The deepest of them, in blocks.</param>
/// <param name="Aim">The question asked: <c>travel</c> or <c>reach</c>.</param>
/// <param name="Cells">The route, as <c>[x, z]</c> pairs.</param>
/// <param name="Places">The route as <c>[x, y, z]</c> at the feet.</param>
/// <param name="Steps">Every step that leaves a walk, in route order.</param>
/// <param name="Up">How many of those steps go up.</param>
/// <param name="Down">How many of those steps go down.</param>
/// <param name="GreatestDifference">The largest difference off any stated wall, in blocks.</param>
/// <param name="Beside">What the record names within <c>?beside=N</c>.</param>
/// <param name="Climb">The steepest climb over a stretch, or null.</param>
public sealed record WalkReadDto(bool Reachable, int Distance, int Blocks, int Falls, int GreatestFall,
    string Aim, IReadOnlyList<int[]> Cells, IReadOnlyList<int[]> Places, IReadOnlyList<WalkStepDto> Steps,
    int Up, int Down, int GreatestDifference, IReadOnlyList<WalkNeighbourDto> Beside, WalkClimbDto? Climb)
{
    /// <summary>The places named and the width held, for a walk that asks them.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WalkWayDto? Way { get; init; }

    /// <summary>Why no way of the asked height was found, or null.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Why { get; init; }
}

/// <summary>What a walk asked by name, width or height found.</summary>
/// <param name="From">What the way starts at.</param>
/// <param name="To">What it ends at.</param>
/// <param name="Ends">How it ends: gone to, or reached from a place.</param>
/// <param name="Wide">The blocks across asked.</param>
/// <param name="Found">The blocks across found.</param>
/// <param name="MostAtOnce">The largest number of blocks a player places at a spot.</param>
/// <param name="Bridged">How many blocks span empty space.</param>
/// <param name="Broken">The blocks of seals broken to walk it.</param>
/// <param name="Narrowest">The pinch, or null where it is wide enough.</param>
public sealed record WalkWayDto(string From, string To, string Ends, int Wide, int Found, int MostAtOnce, int Bridged, int Broken, WalkPinchDto? Narrowest);

/// <summary>The narrowest place of a way.</summary>
/// <param name="At">Where, as <c>[x, y, z]</c>.</param>
/// <param name="Width">How wide the way is there.</param>
/// <param name="Piece">What stands beside it, or null.</param>
public sealed record WalkPinchDto(int[] At, int Width, string? Piece);

/// <summary>The steepest climb of a route, read over a stretch of its run rather than step by step, so single
/// steps up that add up to a cliff read as one. The walk read and every way of the goal read answer it.</summary>
/// <param name="Degrees">The stretch's rise against its run, in whole degrees from level.</param>
/// <param name="From">Where the stretch starts, as <c>[x, y, z]</c>.</param>
/// <param name="To">Where it ends, as <c>[x, y, z]</c>.</param>
public sealed record WalkClimbDto(int Degrees, int[] From, int[] To);

/// <summary>The narrowest stretch of a way: the stretch of run whose broadest point is the narrowest.</summary>
/// <param name="Breadth">The most ground across the way anywhere in the stretch, in blocks, as a station's
/// <c>breadth</c> counts it.</param>
/// <param name="From">Where the stretch starts, as <c>[x, y, z]</c>.</param>
/// <param name="To">Where it ends, as <c>[x, y, z]</c>.</param>
public sealed record WalkNarrowDto(int Breadth, int[] From, int[] To);

/// <summary>How one goal is found (<c>GET /api/map/{slug}/goals</c>); without a seat nothing else is measured.</summary>
/// <param name="Kind"><c>monument</c>, <c>core</c>, <c>wool room</c>, <c>control point</c> or <c>flag</c>.</param>
/// <param name="Name">The goal's own name.</param>
/// <param name="Owner">The defending team; empty for a goal nobody owns.</param>
/// <param name="Box"><c>[minX, minY, minZ, maxX, maxY, maxZ]</c> looked for; each max exclusive.</param>
/// <param name="Seat">Way's end <c>[x, y, z]</c>; null with no ground within 4.</param>
/// <param name="SkyWalk">Walking blocks to nearest open sky, or null where none reachable.</param>
/// <param name="Roof">Block over the seat <c>[x, y, z]</c>; null under open sky.</param>
/// <param name="RoofBy">Build step that laid the roof, or null where unrecorded.</param>
/// <param name="Locations">How many locations lie within 48 blocks of walking distance.</param>
/// <param name="SeenFrom">Share of those locations whose eye sees the goal, 0 to 1.</param>
/// <param name="HiddenBy">Build step that laid most blocks hiding it from them, or null.</param>
/// <param name="Journeys">Every spawn's way to the goal, attackers first.</param>
/// <param name="Ways">Ways into the ground within 4 blocks of the box, widest first.</param>
/// <param name="Faces">A wool room's four faces and void shares; else null.</param>
/// <param name="SkyWay">Stations from seat to open sky; null unless asked with <c>stations</c>.</param>
/// <param name="Crowded">Crowded share round the box, itself left out; null without seat.</param>
/// <param name="CrowdedBy">Build step that laid most blocks in that space, or null.</param>
/// <param name="Rise">Median drop below seat over columns with ground; null without seat.</param>
/// <param name="FallenShare">Share of those columns, void included, over one placed block below seat.</param>
/// <param name="VoidShare">The share of those columns with no ground.</param>
/// <param name="Platform">Count of those columns with ground within a step of seat.</param>
public sealed record GoalReadDto(string Kind, string Name, string Owner, int[] Box, int[]? Seat, int? SkyWalk,
    int[]? Roof, string? RoofBy, int Locations, double SeenFrom, string? HiddenBy,
    IReadOnlyList<GoalJourneyDto> Journeys, IReadOnlyList<GoalWayDto> Ways, IReadOnlyList<RoomFaceDto>? Faces,
    IReadOnlyList<GoalStationDto>? SkyWay = null, double? Crowded = null, string? CrowdedBy = null, int? Rise = null,
    double? FallenShare = null, double? VoidShare = null, int? Platform = null);

/// <summary>One face of a wool room.</summary>
/// <param name="Side"><c>north</c>, <c>east</c>, <c>south</c> or <c>west</c>.</param>
/// <param name="Share">The share of the columns along it that meet the void within 3 blocks straight out.</param>
/// <param name="OnVoid">Whether half or more of them do.</param>
public sealed record RoomFaceDto(string Side, double Share, bool OnVoid);

/// <summary>One way into the ground round a goal.</summary>
/// <param name="Width">How many columns its doorway holds, counted along the edge of the goal's ground where a
/// player steps in; a station's <c>breadth</c> measures the ground across a way instead.</param>
/// <param name="Middle">The location in its middle, as <c>[x, y, z]</c>.</param>
/// <param name="Bridged">Whether a player has to build to cross it.</param>
public sealed record GoalWayDto(int Width, int[] Middle, bool Bridged);

/// <summary>One team's way from its spawn to a goal.</summary>
/// <param name="Team">The team whose spawn it starts at.</param>
/// <param name="Attacks">False where the team defends it; true on a neutral goal.</param>
/// <param name="From">The start, as <c>[x, y, z]</c>.</param>
/// <param name="Length">Blocks of walking distance.</param>
/// <param name="SeenAhead">Share walked when an eye facing ahead first sees it, or null.</param>
/// <param name="SeenTurningRound">The same for an eye looking in every direction, or null.</param>
/// <param name="Roofed">The share of the way's locations with something solid over them.</param>
/// <param name="SkySwitches">Times the way passes between open sky and a roof.</param>
/// <param name="HiddenBy">Build step that laid most hiding blocks on the way, or null.</param>
/// <param name="Crowded">The crowded share of each station's space, averaged over the way.</param>
/// <param name="MostCrowded">Station with the most crowded space, as <c>[x, y, z]</c>.</param>
/// <param name="Climb">Steepest climb, shaped as the walk read's; null where none.</param>
/// <param name="Narrowest">The way's narrowest stretch, read off its stations' breadths.</param>
/// <param name="Stations">Every station in order; null unless asked for with <c>stations</c>.</param>
public sealed record GoalJourneyDto(string Team, bool Attacks, int[] From, int Length, double? SeenAhead,
    double? SeenTurningRound, double Roofed, int SkySwitches, string? HiddenBy, double Crowded,
    int[] MostCrowded, WalkClimbDto? Climb, WalkNarrowDto? Narrowest, IReadOnlyList<GoalStationDto>? Stations = null);

/// <summary>One station of a team's way to a goal: a place the way stands on, in the shape the walk read's
/// <c>places</c> take.</summary>
/// <param name="At">Where the player stands, as <c>[x, y, z]</c>, the block the feet are in.</param>
/// <param name="Along">How far along the way, as a share of its length.</param>
/// <param name="Facing">The yaw of an eye facing the way ahead, in the game's degrees.</param>
/// <param name="SeenAhead">Whether that eye sees the goal.</param>
/// <param name="SeenTurningRound">Whether an eye looking in any direction sees it.</param>
/// <param name="Roofed">Whether something solid stands over the location.</param>
/// <param name="Crowded">The crowded share of the space round the station.</param>
/// <param name="Grade">The grade of the stretch of way ahead, in degrees from level, negative where it falls; the
/// largest along a way is its <c>climb</c>.</param>
/// <param name="Breadth">How much ground stands across the way at the station, square to its heading, in
/// blocks: the station and the columns beside it a player stands on within a step of the one before.</param>
public sealed record GoalStationDto(int[] At, double Along, double Facing, bool SeenAhead, bool SeenTurningRound,
    bool Roofed, double Crowded, int Grade, int Breadth);

/// <summary>One picture of the board from a player's eye (<c>GET /api/map/{slug}/views</c>): what it looks at,
/// where the eye stands where the view says so, and the <c>render/eye</c> query words that draw it.</summary>
/// <param name="Id">The view's id — <c>view-N</c> for one an author kept, a word naming the thing for one
/// the studio suggests.</param>
/// <param name="Name">What the gallery calls it.</param>
/// <param name="Kept">Whether an author kept it; false for one the studio suggests from the board.</param>
/// <param name="LookX">The thing looked at, east–west.</param>
/// <param name="LookZ">The same, north–south.</param>
/// <param name="FromX">Where the eye stands, east–west, or null for a view that leaves the eye to find its
/// own place.</param>
/// <param name="FromZ">The same, north–south.</param>
/// <param name="Y">The eye's height, or null for a player's eye over the ground it stands on.</param>
/// <param name="Pitch">How far the eye tips down, in degrees, or null to tip it to the middle of what it
/// looks at.</param>
/// <param name="Query">The query words <c>GET …/render/eye</c> draws this view with; a caller adds its own
/// <c>width</c> and <c>height</c>.</param>
/// <param name="Eye">The camera the view resolves to on the board as it is built — where the eye ends up
/// standing when the view leaves it to find its own place — or null where the server has no block textures to
/// resolve it with, or no place sees what the view looks at.</param>
/// <param name="Own">Whether this is the board's own straight-down view, which every board keeps: it can be
/// changed, and it is never let go.</param>
/// <param name="Yaw">Which way the eye turns, in the game's degrees, where the view states it whole; null for a
/// view that faces what it looks at.</param>
/// <param name="Picture">Whether the map's picture — the <c>map.png</c> an export carries — is drawn from this
/// view: the kept view marked as it, else the board's overview.</param>
public sealed record MapViewDto(string Id, string Name, bool Kept, int LookX, int LookZ,
    int? FromX, int? FromZ, double? Y, double? Pitch, string Query, EyeCameraDto? Eye = null, bool Own = false,
    double? Yaw = null, bool Picture = false);

/// <summary>Every view a map has: the studio's suggestions first, then the ones kept.</summary>
/// <param name="Views">The views, suggestions first.</param>
/// <param name="Undrawable">Why none of them can be drawn on this server — the block textures are not
/// there — or null where they can.</param>
/// <param name="Change">The map's latest change when the views were listed: the board their pictures are of,
/// and the change a note written on one of them was written at. 0 is before the map's first kept change.</param>
public sealed record MapViewsDto(IReadOnlyList<MapViewDto> Views, string? Undrawable, long Change);

/// <summary>A view to keep (<c>POST /api/map/{slug}/views</c>), or what a kept view becomes
/// (<c>PUT /api/map/{slug}/views/{viewId}</c>).</summary>
/// <param name="Name">What to call it. Blank takes <c>View N</c> for a new view and keeps the name of one
/// being changed.</param>
/// <param name="LookX">The thing to look at, east–west.</param>
/// <param name="LookZ">The same, north–south.</param>
/// <param name="FromX">Where to stand, east–west; null leaves the eye to find its own place.</param>
/// <param name="FromZ">The same, north–south, stated together with <paramref name="FromX"/>.</param>
/// <param name="Y">The eye's height, 0 to 320; null stands it a player's eye over the ground.</param>
/// <param name="Pitch">How far the eye tips down, −90 to 90 degrees, 90 straight down — an aerial shot is an eye
/// raised with <paramref name="Y"/> and tipped down with this; null tips it to the middle of what it looks
/// at.</param>
/// <param name="Yaw">Which way the eye turns, in the game's degrees — 0 south, 90 west, 180 north, −90 east, from −180 to 180.
/// Stated with <paramref name="FromX"/>, <paramref name="FromZ"/> and <paramref name="Y"/>, it states the camera
/// whole and <paramref name="LookX"/>, <paramref name="LookZ"/> is only where its middle lands; null faces what
/// it looks at.</param>
/// <param name="Picture">True draws the map's picture from this view, and from no other; false stops drawing it
/// from this one, which leaves the overview. Null leaves a changed view as it was and a new one not.</param>
public sealed record MapViewKeepRequest(string? Name, int LookX, int LookZ,
    int? FromX = null, int? FromZ = null, double? Y = null, double? Pitch = null, double? Yaw = null,
    bool? Picture = null);

/// <summary>One reading of a map's report, or the finding that says why there is none.</summary>
/// <param name="Name">The name of the reading, such as <c>slopes</c>.</param>
/// <param name="Route">The route that answers it alone, prefixed <c>POST</c> where posted.</param>
/// <param name="Text">The reading as text, or null where there is none.</param>
/// <param name="Missing">Why there is no reading, or null where there is one.</param>
public sealed record MapReportReadDto(string Name, string Route, string? Text, Vocabulary.Finding? Missing);

/// <summary>One picture of a map's report, or the finding that says why there is none.</summary>
/// <param name="Name">What it shows, such as <c>isometric</c> or a view.</param>
/// <param name="Route">The <c>GET</c> route under the map that draws it.</param>
/// <param name="Png">The picture as base64 PNG, drawn only on <c>?pictures=true</c>.</param>
/// <param name="Missing">Why it was not drawn, or null.</param>
public sealed record MapReportPictureDto(string Name, string Route, string? Png, Vocabulary.Finding? Missing);

/// <summary>The numbers a report opens on.</summary>
/// <param name="Walked">Ground cells whose greatest difference is walked.</param>
/// <param name="ClimbOne">Cells that take one placed block.</param>
/// <param name="ClimbMore">Cells that take two or more.</param>
/// <param name="Placed">Pieces the decoration placed.</param>
/// <param name="Declined">Pieces the document names and the world lacks.</param>
/// <param name="GreatestDifference">The greatest difference on a fewest-blocks walk to a goal.</param>
/// <param name="GreatestRoute">The route with it, as the report names it.</param>
/// <param name="Says">The lines the text report opens on.</param>
public sealed record MapReportHeadlineDto(int Walked, int ClimbOne, int ClimbMore, int Placed, int Declined,
    int? GreatestDifference, string? GreatestRoute, IReadOnlyList<string> Says);

/// <summary>Everything a drive reads back about a stored map, off one build (<c>GET /api/map/{slug}/report</c>):
/// the three numbers first, then every reading in the order a reader meets them, then the pictures by the
/// routes that draw them.</summary>
/// <param name="Slug">The map.</param>
/// <param name="Change">The change of the map the report reads — its latest.</param>
/// <param name="Headline">The three numbers.</param>
/// <param name="Reads">Every reading, each with the route that answers it alone.</param>
/// <param name="Pictures">Every picture, by the route that draws it.</param>
public sealed record MapReportDto(string Slug, long Change, MapReportHeadlineDto Headline,
    IReadOnlyList<MapReportReadDto> Reads, IReadOnlyList<MapReportPictureDto> Pictures);

/// <summary>Every criterion the map is judged by, and what the built map fails of them.</summary>
/// <param name="Criteria">How many subjects meet each criterion of the catalogue.</param>
/// <param name="Findings">A finding for each failed judgement.</param>
/// <param name="Front">The middle zone against the front, in words, or null.</param>
/// <param name="Met">A report for each met judgement; absent unless asked for.</param>
public sealed record CriteriaReadDto(IReadOnlyList<CriterionMetDto> Criteria, IReadOnlyList<Finding> Findings, string? Front,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<Finding>? Met = null);

/// <summary>One criterion the map is judged by; <c>GET /api/rules</c> says what it asks.</summary>
/// <param name="Name">The criterion's name.</param>
/// <param name="Met">How many subjects meet it.</param>
/// <param name="NothingToJudge">Whether the built map gives it nothing, or never asks it.</param>
public sealed record CriterionMetDto(string Name, int Met, bool NothingToJudge);

/// <summary>One of a criterion's limits.</summary>
/// <param name="Name">The limit's name.</param>
/// <param name="Low">The least value that meets it, or null.</param>
/// <param name="High">The greatest value that meets it, or null.</param>
/// <param name="Unit">The unit of the numbers.</param>
/// <param name="Counts">What a count counts, or null.</param>
/// <param name="Words">The range and its unit, in words.</param>
public sealed record LimitDto(string Name, double? Low, double? High, MeasureUnit Unit, string? Counts, string Words);
