using System.Text.Json;
using System.Text.Json.Serialization;
using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Pgm.Authoring;

/// <summary>
/// Declarative authoring intent — the source of truth for a <b>new</b> map
/// (docs/pgm/new-map-authoring.md). The author states what they want; a generator projects it
/// into the PGM document (teams/kits/regions/filters/apply-rules/spawns). Persisted as a
/// <c>map_intent_json</c> artifact, outside the entity-replace codec (like the draft sidecar).
/// <para>Teams slice: teams, per-team spawns + protection, and the observer (<c>&lt;default&gt;</c>)
/// spawn. Build/wools slices extend this record later.</para>
/// <para>A <b>record</b> so a pass that rewrites part of an intent can say <c>intent with { … }</c> and
/// carry the rest. Rebuilding it by naming every field is how <see cref="SymmetryExpander"/> silently
/// deleted the four slices added after it was written: a whole map's cores and destroyables vanished from
/// the export, and nothing said so. Carrying is the default; transforming is the thing that must be
/// spelled out.</para>
/// </summary>
public sealed record MapIntent
{
    /// <summary>Teams to generate. Null leaves the doc's existing teams untouched (e.g. a map that was
    /// pre-seeded with teams); a non-empty list replaces them.</summary>
    public List<TeamDef>? Teams { get; init; }

    /// <summary>Shared player cap for every generated team (symmetric map → one number).</summary>
    public int MaxPlayers { get; init; } = 12;

    /// <summary>Where each team enters the map, one entry per team. A spawn names the region it stands in
    /// and the way the player faces on arriving.</summary>
    public List<SpawnIntent> Spawns { get; init; } = new();

    /// <summary>The observer / <c>&lt;default&gt;</c> spawn (pre-game + spectators). Every PGM map needs one.</summary>
    public ObserverIntent? Observer { get; init; }

    /// <summary>Buildable space (docs/pgm/new-map-authoring.md §5): the build height cap and the
    /// areas/bridges where building is allowed. The generator unions them and wires the void boundary.</summary>
    public BuildIntent? Build { get; init; }

    /// <summary>The water lanes — the gaps that open mid-match (docs/pgm/water-lanes.md). Null/empty
    /// leaves them untouched, which is every map that has none.</summary>
    public WaterLaneIntent? WaterLanes { get; init; }

    /// <summary>The objective wools. One per defending team on a symmetric map; each is captured by the
    /// other N−1 teams (one monument each). Null/empty leaves objectives untouched.</summary>
    public List<WoolIntent>? Wools { get; init; }

    /// <summary>The destroyable (DTM) objectives. One per defending team on a symmetric map, broken by the
    /// other N−1 teams — so unlike a wool there are no per-capturing-team monuments to map. Null/empty leaves
    /// them untouched, which is every CTW map.</summary>
    public List<DestroyableIntent>? Destroyables { get; init; }

    /// <summary>The core (DTC) objectives. One per defending team on a symmetric map, breached by the others.
    /// Null/empty leaves them untouched.</summary>
    public List<CoreIntent>? Cores { get; init; }

    /// <summary>The capture points (CP/KotH). <b>Unlike every other objective these are owned by nobody</b>,
    /// so they do not fan by team: a point at the board's centre of symmetry is one point, and a point off it
    /// is fanned onto its own orbit images (<see cref="SymmetryExpander"/>). An author states the centre and
    /// one side; the expander produces the rest. Null/empty leaves them untouched.</summary>
    public List<ControlPointIntent>? ControlPoints { get; init; }

    /// <summary>The flags (<c>docs/pgm/flags.md</c>): King of the Flag's, owned by nobody and scoring for whoever
    /// holds one, whose posts fan by position as a capture point's do; and Capture the Flag's, each owned by a team,
    /// which fan by team as a core does. Null leaves the map's flags untouched.</summary>
    public List<FlagIntent>? Flags { get; init; }

    /// <summary>The score boxes: each pays a team for every player of theirs who walks into it, and sends that
    /// player home (<c>docs/pgm/score-boxes.md</c>). A box belongs to the team it scores for, so it fans by team
    /// as a spawn does. Null leaves the map's boxes untouched.</summary>
    public List<ScoreBoxIntent>? ScoreBoxes { get; init; }

    /// <summary>The zones the author states beside the ones the other slices write — a region with rules of its
    /// own: who may enter, whether blocks are placed or broken there, whether anyone is hurt, a kit given inside
    /// (<c>docs/pgm/zones.md</c>). A team's zone fans by team; one with no team orbits by position, as a build
    /// region does. Null leaves the map's zones untouched.</summary>
    public List<ZoneIntent>? Zones { get; init; }

    /// <summary>The shops this board sells from, each with the keeper that opens it. <b>They do not fan by
    /// team and they carry no coordinates</b>: a shop is one catalogue for the whole map, and its keeper is
    /// placed by <see cref="ShopGenerator"/> at every team's spawn — one per shop per spawn, standing on the
    /// spawn's own floor beside the point players arrive on. Null/empty leaves the map's shops untouched.</summary>
    public List<ShopIntent>? Shops { get; init; }

    /// <summary>What the board <b>mints</b>: the generators that drop items on a clock for players to pick up
    /// (<c>docs/pgm/shops.md</c> §10). A spawn kit and the kill reward derived from it are the only other item
    /// sources a generated board has, so a shop priced in anything else — which is 764 of the corpus's 907
    /// icons — needs one of these. Null/empty is a board that mints nothing, which is every map with no
    /// economy. They do not fan: a board's mints differ in place, rate and tier, so each is stated.</summary>
    public List<SpawnerIntent>? Spawners { get; init; }

    /// <summary>The score that ends the match. Null takes
    /// <see cref="ObjectiveDefaults.ControlPointScoreLimit"/> on a board that carries a scoring capture
    /// point, which is the corpus's own answer, and nothing at all on a board that does not — and that
    /// difference is load-bearing rather than cosmetic: with no <c>&lt;score&gt;</c> element PGM builds no
    /// score module, and a point's <c>points</c> rate then pays nothing for the whole match. Zero is an
    /// author saying they want no limit, and is left alone.</summary>
    public int? ScoreLimit { get; init; }

    /// <summary>What a kill pays the killer's team. A board whose kills pay is a team deathmatch, played to a score
    /// or, with neither limit stated, to <see cref="ObjectiveDefaults.DeathmatchTimeLimit"/>. Null or zero pays
    /// nothing.</summary>
    public int? KillPoints { get; init; }

    /// <summary>How long the match runs and what decides it when the time runs out (<c>docs/pgm/match.md</c>).
    /// Null leaves the map's time limit untouched; an empty duration states none.</summary>
    public TimeLimitIntent? TimeLimit { get; init; }

    /// <summary>How the dead come back. Null leaves the map's own respawn untouched.</summary>
    public RespawnIntent? Respawn { get; init; }

    /// <summary>The lives each player has: a team with nobody left alive is out, so a board that states them is
    /// played to the last team standing as well as to its goals. Null leaves the map's blitz untouched; zero states
    /// none.</summary>
    public int? Lives { get; init; }

    /// <summary>Whether every hit with a weapon kills. Null leaves the map's rage untouched.</summary>
    public bool? Rage { get; init; }

    /// <summary>The height a player falls into the void below, dying with what they carry, whatever ground is
    /// under them. Null states none.</summary>
    public int? KillHeight { get; init; }

    /// <summary><b>When each objective stops being what it is made of.</b> A destroy map whose monuments and
    /// cores stay obsidian for the whole match is a map that does not end: the material is what makes a goal
    /// a goal, and the ladder is what makes it winnable. Null takes
    /// <see cref="ObjectiveModes.Default"/> on a map that carries a destroyable or a core, which is the
    /// corpus's own answer; an empty list is an author saying they want none, and is left alone.
    ///
    /// <para>Map-level, so it does not fan: a mode is a clock, and both teams play the same one.</para></summary>
    public List<ModeIntent>? Modes { get; init; }

    /// <summary>What this map is played as, derived from the objective modules it carries — the one rule,
    /// <see cref="PgmStudio.Domain.Gamemodes.From"/>, which a parsed <c>MapModel</c> answers the same way.
    /// It is a set because CTW, DTM and DTC coexist, and it is what the <c>&lt;gamemode&gt;</c> elements and
    /// the observer stand's own signs are both written from, so the map and the sign in it cannot
    /// disagree.</summary>
    public IReadOnlyList<string> Gamemodes =>
    [
        .. Domain.Gamemodes.From(
            hasWools: Wools is { Count: > 0 },
            hasRealDestroyable: Destroyables is { Count: > 0 },
            hasCores: Cores is { Count: > 0 },
            // What the studio authors is a hill, so the board is KotH rather than CP: one PGM module, and the
            // spelling is the choice. A board is a deathmatch only where its kills pay; a capture board's <score>
            // states the limit it ends at and nothing else.
            hasControlPoints: false,
            hasKing: ControlPoints is { Count: > 0 },
            // A team's flag is CTF, the tag PGM derives from any flag; one nobody owns is King of the Flag, which a
            // map states.
            hasFlags: Flags?.Any(flag => flag.Owned && flag.Posts.Count > 0) ?? false,
            scoresKillsOrDeaths: KillPoints > 0,
            hasBlitz: Lives > 0,
            hasRage: Rage == true),
        .. (Flags?.Any(flag => !flag.Owned) ?? false ? [Domain.Gamemodes.Kotf] : Array.Empty<string>()),
        // PGM tags a box auxiliary and derives no gamemode from it, so a score box board states its own.
        .. (ScoreBoxes is { Count: > 0 } ? [Domain.Gamemodes.Scorebox] : Array.Empty<string>()),
    ];

    /// <summary>Map identity: name + authors/contributors. Version (1.0) and proto (1.5.1) are fixed; the
    /// gamemode and the objective text are auto-derived from which objective modules the intent carries
    /// (<see cref="MetaGenerator"/>), not authored.</summary>
    public MetaIntent? Meta { get; init; }

    /// <summary>The confirmed symmetry of the map, which fans the authored orbit unit onto the other teams.</summary>
    public SymmetryFrame? Symmetry { get; init; }

    /// <summary>Authoring aid (Teams step): island id → team id, colour-coding which team each island
    /// belongs to. Consumed by the <b>Spawn step</b> (not the generator): a spawn placed on a tagged island
    /// takes that island's team, and each orbit-filled spawn is (re)assigned by the island it lands on —
    /// making team inference + the orbit more accurate. Untagged islands stay neutral (e.g. a contested
    /// centre). Persisted with the intent.</summary>
    public Dictionary<string, string> IslandTeams { get; init; } = new();

    /// <summary>Block-coordinate structure directives the world-export path stamps into the synthesised world
    /// (docs/generator/rules-history.md ST1–ST4): entrance redstone lines, iron cubes, and
    /// pre-built approach walls. Filled only by the plan compiler (all coordinates already resolved and fanned
    /// across the symmetry orbit); null on hand-authored / imported intents, which behave exactly as before.</summary>
    public StructureIntent? Structures { get; init; }

    // Terrain-paint theming is not carried on the intent: it lives on the sketch model (a theme registry
    // + per-shape override on SketchLayout), resolved at export by TerrainThemeScope from the sketch geometry.
}

/// <summary>The plan-compiled layout structures, in absolute world block coordinates already fanned across the
/// symmetry orbit (docs/generator/rules-history.md ST1–ST4). Consumed by the sketch world-export path.</summary>
public sealed record StructureIntent
{
    /// <summary>Wool-room entrance redstone lines: a wire row with an end torch each side (ST1).</summary>
    public List<RedstoneLine> RedstoneLines { get; init; } = new();

    /// <summary>The iron cubes standing on a piece that carries no room, each already resolved to the
    /// footprint it stamps on (ST2/ST3). A marker whose cube does not fit inside its piece resolves
    /// unplaceable and is not here at all (WX9).</summary>
    public List<IronCube> IronCubes { get; init; } = new();

    /// <summary>Pre-built bedrock approach walls (ST4).</summary>
    public List<WallStructure> Walls { get; init; } = new();

    /// <summary>Defence chests, each standing at its own block (ST4).</summary>
    public List<ChestMarker> Chests { get; init; } = new();

    /// <summary>True when every directive list is empty (no structures to stamp).</summary>
    public bool IsEmpty => RedstoneLines.Count == 0 && IronCubes.Count == 0 && Walls.Count == 0 && Chests.Count == 0;
}

/// <summary>An entrance redstone line: a straight wire row between the two block ends (inclusive), a torch at
/// each end, laid on top of the surface.</summary>
/// <param name="X1">One end of the wire row, east–west.</param>
/// <param name="Z1">That end, north–south.</param>
/// <param name="X2">The other end, east–west.</param>
/// <param name="Z2">That end, north–south.</param>
/// <param name="Stamp">Which stamping of the structure this is, so the same line lays identically on every
/// export.</param>
/// <param name="Layer">The layer whose ground it stands on, or null for the board's ground. A hall's floor is the
/// layer <c>enclosure &lt;id&gt;</c>; with no layer named, a thing over a hall stands on the ground over its roof.</param>
[method: JsonConstructor]
public readonly record struct RedstoneLine(int X1, int Z1, int X2, int Z2, StampId Stamp = default, string? Layer = null);

/// <summary>A resolved iron cube: <see cref="RoomFrames.IronSpan"/> blocks square, standing on the surface
/// its footprint spans (ST3). The corner rather than the marker, because the marker is what an author places
/// and this is what the world gets — <see cref="RoomFrames.PlaceIron"/> is the one thing that turns one into
/// the other, and a marker whose cube would not fit its piece produces none at all (WX9).
/// <see cref="Renew"/> flags a marker inside a spawn-role piece — its cube regrows via the map.xml renewables
/// wiring (ST2).</summary>
/// <param name="MinX">The cube's minimum corner, east–west.</param>
/// <param name="MinZ">That corner, north–south.</param>
/// <param name="Renew">Whether the marker sits inside a spawn-role piece, in which case the cube regrows
/// through the map's renewables wiring.</param>
/// <param name="Stamp">Which stamping of the structure this is.</param>
/// <param name="Id">The piece's id, which the piece route finds it by.</param>
/// <param name="Layer">The layer whose ground it stands on, or null for the board's ground. A hall's floor is the
/// layer <c>enclosure &lt;id&gt;</c>; with no layer named, a thing over a hall stands on the ground over its roof.</param>
[method: JsonConstructor]
public readonly record struct IronCube(int MinX, int MinZ, bool Renew, StampId Stamp = default, string Id = "", string? Layer = null);

/// <summary>A bedrock approach wall: a <see cref="Line"/> through block corners, <see cref="Thickness"/> thick,
/// from its ground up to <see cref="TopY"/> (ST4).</summary>
/// <param name="Points">Its block corners in order, one more for every bend.</param>
/// <param name="TopY">The height it rises to over silent ground, inclusive.</param>
/// <param name="Stamp">Which stamping of the structure this is.</param>
/// <param name="Id">The piece's id, which the piece route finds it by.</param>
/// <param name="StampsOff">The stamps switched off for it; null runs every one.</param>
/// <param name="Layer">The layer whose ground it stands on; null for the board's.</param>
[method: JsonConstructor]
public readonly record struct WallStructure(
    int[][] Points, int TopY, StampId Stamp = default, string Id = "",
    [property: WordSet(typeof(StampSwitches))] string[]? StampsOff = null, string? Layer = null)
{
    /// <summary>Its corners, in order.</summary>
    public IReadOnlyList<(int X, int Z)> Corners() => [.. Points.Select(point => (point[0], point[1]))];

    /// <summary>Its first corner.</summary>
    [JsonIgnore] public (int X, int Z) Start => (Points[0][0], Points[0][1]);

    /// <summary>Its last corner.</summary>
    [JsonIgnore] public (int X, int Z) End => (Points[^1][0], Points[^1][1]);

    /// <summary>How thick a wall is, across its line, in blocks.</summary>
    public const int Thickness = 2;

    /// <summary>The line through its corners, half its thickness to each side.</summary>
    public Shape Line() => Shape.Line([.. Points.Select(point => new double[] { point[0], point[1] })], Thickness / 2.0);

    /// <summary>The columns the wall stands in.</summary>
    public IEnumerable<(int X, int Z)> Cells() => Line().Cells();

    /// <summary>The block rectangle those columns span, max-exclusive; empty at its first corner where it has none.</summary>
    public ColumnRect Bounds()
    {
        var cells = Cells().ToList();
        return cells.Count == 0 ? new ColumnRect(Start.X, Start.Z, Start.X, Start.Z) : ColumnRect.Around(cells);
    }

    /// <summary>Whether <paramref name="other"/> runs through the same corners, either way along.</summary>
    public bool SameLine(WallStructure other) =>
        Corners().SequenceEqual(other.Corners()) || Corners().SequenceEqual(other.Corners().Reverse());
}

/// <summary>A defence chest standing on the ground at one block, fronting <see cref="Facing"/>: the supply an
/// approach wall's attackers or defenders take building blocks from (ST4).</summary>
/// <param name="X">The block it stands in, east–west.</param>
/// <param name="Z">That block, north–south.</param>
/// <param name="Facing">The way its lid opens toward, as an edge word (<c>-z</c>, <c>+z</c>, <c>-x</c>,
/// <c>+x</c>).</param>
/// <param name="Stamp">Which stamping of the structure this is.</param>
/// <param name="Id">The piece's id, which the piece route finds it by.</param>
/// <param name="Layer">The layer whose ground it stands on, or null for the board's ground. A hall's floor is the
/// layer <c>enclosure &lt;id&gt;</c>; with no layer named, a thing over a hall stands on the ground over its roof.</param>
[method: JsonConstructor]
public readonly record struct ChestMarker(int X, int Z, string Facing, StampId Stamp = default, string Id = "", string? Layer = null);

/// <summary>An authored author/contributor: a Minecraft <b>username</b> plus an optional contribution
/// note; the endpoint resolves the username to a uuid via <c>MojangClient</c> before saving.
/// <para>Reads a bare string as the name it always was — see <see cref="AuthorIntentJson"/>.</para></summary>
[JsonConverter(typeof(AuthorIntentJson))]
public sealed record AuthorIntent
{
    /// <summary>The author's Minecraft username. The export resolves it to the uuid the contract stores.</summary>
    public string Name { get; init; } = "";

    /// <summary>What they contributed, or absent for a plain credit.</summary>
    public string? Contribution { get; init; }
}

/// <summary>
/// Reads an author written before the note existed. A stored intent from then carries
/// <c>"authors": ["rockymine", "Ruediger_LP"]</c> — the username alone — and today's record is an object, so
/// the whole document failed to deserialize: not the intent endpoint, not the 3-D preview's build, not the
/// export. One map's authors made everything else about it unreadable.
///
/// <para>Upgrading on read is the discipline this studio already keeps for stored documents
/// (<c>HouseStyleJson.Upgrade</c>, <c>TerrainThemeJson.Upgrade</c>, and the reason <c>RQ3</c> is a complaint
/// rather than a refusal): a snapshot outlives the shape it was written in, and the alternative is a
/// migration that fixes the rows in one database and still cannot read a document exported before it. Writing
/// is unchanged — the object goes out, so a document is stored in today's shape the first time it is saved.</para>
/// </summary>
public sealed class AuthorIntentJson : JsonConverter<AuthorIntent>
{
    public override AuthorIntent Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
            return new AuthorIntent { Name = reader.GetString() ?? "" };

        string name = "", contribution = "";
        var depth = reader.CurrentDepth;
        while (reader.Read() && !(reader.TokenType == JsonTokenType.EndObject && reader.CurrentDepth == depth))
        {
            if (reader.TokenType != JsonTokenType.PropertyName) continue;
            var property = reader.GetString();
            reader.Read();
            if (string.Equals(property, "name", StringComparison.OrdinalIgnoreCase))
                name = reader.TokenType == JsonTokenType.String ? reader.GetString() ?? "" : "";
            else if (string.Equals(property, "contribution", StringComparison.OrdinalIgnoreCase))
                contribution = reader.TokenType == JsonTokenType.String ? reader.GetString() ?? "" : "";
            else reader.Skip();
        }
        return new AuthorIntent { Name = name, Contribution = contribution.Length > 0 ? contribution : null };
    }

    public override void Write(Utf8JsonWriter writer, AuthorIntent value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteString("name", value.Name);
        if (value.Contribution is { Length: > 0 } note) writer.WriteString("contribution", note);
        writer.WriteEndObject();
    }
}

/// <summary>Authored map identity.</summary>
public sealed record MetaIntent
{
    /// <summary>The map's title.</summary>
    public string Name { get; init; } = "";

    /// <summary>When the map was made, as <c>yyyy-mm-dd</c>. Stated by whoever authors the map — the studio
    /// has no way to know it and does not invent one, so an intent that says nothing writes no
    /// <c>&lt;created&gt;</c>.</summary>
    public string Created { get; init; } = "";

    /// <summary>Who made it.</summary>
    public List<AuthorIntent> Authors { get; init; } = new();

    /// <summary>Who helped, credited apart from the authors.</summary>
    public List<AuthorIntent> Contributors { get; init; } = new();
}

/// <summary>A build area or water lane drawn as a ring of block corners, with the id the piece route finds it by.</summary>
/// <param name="Points">Its <c>[x, z]</c> corners on whole blocks, in ring order.</param>
/// <param name="Id">The piece's id.</param>
/// <param name="StampsOff">Its switched off <see cref="StampSwitches"/>; null runs every stamp.</param>
[method: JsonConstructor]
public sealed record PieceArea(
    int[][] Points, string Id = "",
    [property: WordSet(typeof(StampSwitches))] string[]? StampsOff = null)
{
    /// <summary>The area over a rectangle on whole blocks, its corners from the low one round.</summary>
    /// <exception cref="ArgumentException">A bound is off the block grid.</exception>
    public static PieceArea Rectangle(double minX, double minZ, double maxX, double maxZ, string id = "", string[]? stampsOff = null)
    {
        int Whole(double bound) => bound == Math.Floor(bound) ? (int)bound
            : throw new ArgumentException($"a play piece's area is on whole blocks, and {bound} is not", nameof(minX));
        int west = Whole(minX), north = Whole(minZ), east = Whole(maxX), south = Whole(maxZ);
        return new([[west, north], [east, north], [east, south], [west, south]], id, stampsOff);
    }

    /// <summary>An unnamed area over <paramref name="rect"/>.</summary>
    public static implicit operator PieceArea(PgmRectangle rect) => Rectangle(rect.MinX, rect.MinZ, rect.MaxX, rect.MaxZ);

    /// <summary>Its corners.</summary>
    [JsonIgnore] public IReadOnlyList<(int X, int Z)> Corners => [.. Points.Select(point => (point[0], point[1]))];

    /// <summary>The rectangle round it.</summary>
    [JsonIgnore] public PgmRectangle Bounds => new(
        Points.Min(point => point[0]), Points.Min(point => point[1]), Points.Max(point => point[0]), Points.Max(point => point[1]));

    /// <summary>The columns it holds, each tested at its centre.</summary>
    public IEnumerable<(int X, int Z)> Cells() => Shape.Inside([.. Points.Select(point => new double[] { point[0], point[1] })]);

    /// <summary>The columns it holds, as one set.</summary>
    public Columns Columns() => PgmStudio.Geom.Columns.Of(Cells());

    /// <summary>The area with each corner carried by <paramref name="map"/>, rounded, wound and begun as a rectangle's.</summary>
    public PieceArea Mapped(Func<double, double, (double X, double Z)> map)
    {
        var ring = Points.Select(point => map(point[0], point[1]))
            .Select(moved => new[] { (int)Math.Round(moved.X), (int)Math.Round(moved.Z) }).ToList();
        long twiceArea = 0;
        for (var i = 0; i < ring.Count; i++)
            twiceArea += (long)ring[i][0] * ring[(i + 1) % ring.Count][1] - (long)ring[(i + 1) % ring.Count][0] * ring[i][1];
        if (twiceArea < 0) ring.Reverse();
        var first = ring.IndexOf(ring.MinBy(point => (point[0], point[1]))!);
        return this with { Points = [.. ring.Skip(first), .. ring.Take(first)] };
    }

    /// <summary>Whether <paramref name="other"/> has the same corners in any order and rotation of the ring.</summary>
    public bool SameGround(PieceArea other) => Corners.ToHashSet().SetEquals(other.Corners);

    /// <inheritdoc />
    public bool Equals(PieceArea? other) =>
        other is not null && Id == other.Id && Corners.SequenceEqual(other.Corners)
        && (StampsOff ?? []).SequenceEqual(other.StampsOff ?? []);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(Id, Points.Length, Points.Length > 0 ? Points[0][0] : 0);
}

/// <summary>Where players may build. <see cref="Areas"/> are the buildable rectangles (the over-void
/// bridges/platforms — the islands' terrain is auto-buildable via the void filter, so it needs no rect,
/// see new-map-authoring.md §5); they're unioned and the void boundary is wired automatically.
/// <see cref="Holes"/> are no-build cutouts subtracted from that union (PGM <c>complement</c>) — genuine
/// authored intent, unlike incidental union overlaps (which PGM ignores).
/// <para>What a board says about the void is that boundary and nothing else: the generator wires one rule,
/// over the ground outside the buildable region, in the shape <c>docs/pgm/template.xml</c> writes.</para></summary>
public sealed record BuildIntent
{
    /// <summary>Y cap above which no block placement is allowed (null = no ceiling).</summary>
    public int? MaxHeight { get; init; }

    /// <summary>The buildable rectangles (over-void footprints/bridges), unioned by the generator.</summary>
    public List<PieceArea> Areas { get; init; } = new();

    /// <summary>No-build cutouts subtracted from the area union (emitted as a <c>complement</c>). Empty →
    /// no holes (plain union). Orbited alongside <see cref="Areas"/> on symmetric maps.</summary>
    public List<PgmRectangle> Holes { get; init; } = new();

    /// <summary>What a player may do to the board's blocks (<see cref="BuildModes"/>). Null takes
    /// <see cref="ModeFor"/>: built on where the map carries a wool, a destroyable or a core, and left alone
    /// where it is played for control.</summary>
    [WordSet(typeof(BuildModes))]
    public string? Mode { get; init; }

    /// <summary>The materials an <see cref="BuildModes.Only"/> board lets players place and break, as PGM
    /// material names.</summary>
    public List<string> Materials { get; init; } = new();

    /// <summary>The mode this intent's board is played under: the stated one, or the default its objectives
    /// imply.</summary>
    public string ModeFor(MapIntent intent) => Mode
        ?? (intent.Wools is { Count: > 0 } || intent.Destroyables is { Count: > 0 } || intent.Cores is { Count: > 0 }
            ? BuildModes.Void
            : BuildModes.Never);
}

/// <summary>
/// The water lanes (docs/pgm/water-lanes.md): gaps that become bridgeable part-way through the match,
/// adding a late route to the wool. <see cref="Rects"/> are the footprints, and they carry no Y because a lane
/// is always the single block layer at <c>y=0</c> — the one PGM's void filter reads.
/// <para>Deliberately separate from <see cref="BuildIntent.Areas"/>, which it is the opposite of: a build area
/// is open from the first tick, and a lane is closed until it opens. The generator emits the region and the
/// shared include, and nothing else — the fragment the server resolves supplies the whole mechanism, so
/// authoring one is naming a place under an agreed id.</para>
/// </summary>
public sealed record WaterLaneIntent
{
    /// <summary>The lane footprints in map coordinates, orbited on symmetric maps. Empty → no lanes.</summary>
    public List<PieceArea> Rects { get; init; } = new();
}

/// <summary>A team to generate. <see cref="Id"/> is the stable identifier rules/spawns reference and the
/// source of the naming slug; <see cref="Color"/> is the display colour (may be multi-word, e.g. "dark red").</summary>
public sealed record TeamDef
{
    /// <summary>What the rest of the intent names the team by.</summary>
    public string Id { get; init; } = "";

    /// <summary>The team as a player reads it.</summary>
    public string Name { get; init; } = "";

    /// <summary>The colour it plays in.</summary>
    public string Color { get; init; } = "";
}

/// <summary>One team's spawn: where players materialise (<see cref="Point"/>), the region that ground is
/// (<see cref="Protection"/>) and the house raised on it (<see cref="House"/>). The kit is the fixed
/// Standard preset (not author-selectable yet — see <c>TeamsGenerator</c>), so it isn't part of the intent.</summary>
public sealed record SpawnIntent
{
    /// <summary>The piece's id, unique among the intent's play pieces (<see cref="PlayIds"/>).</summary>
    public string Id { get; init; } = "";

    /// <summary>Which layer's surface this stands on, or null for the top one. A stacked board has a surface
    /// per layer, and a thing stated for a hall lands on the deck roofing it unless it says which layer it
    /// meant.</summary>
    public string? Layer { get; init; }

    /// <summary>Which authored unit this is an image of, and which image — set by whoever fanned the orbit,
    /// carried through to the stamper, and recorded as the column's owner. The stamper cannot derive it: it
    /// receives an entry out of an already-fanned list and can only count.</summary>
    public StampId Stamp { get; init; }

    /// <summary>Whether this entry is a mirror image of the authored unit — set by whoever fanned the orbit
    /// (<c>Symmetry.Reflects</c>) and carried onto the room's frame (<c>RoomFrame.Reflected</c>). A reflection
    /// swaps left and right, so every choice the room's walls cannot centre is taken from the other hand and
    /// the image stamps as the mirror of the original. False on an entry nobody fanned.</summary>
    public bool Reflected { get; init; }

    /// <summary>The team that enters here, by id.</summary>
    public string Team { get; init; } = "";

    /// <summary>Where players materialise.</summary>
    public Pt Point { get; init; }

    /// <summary>The region the spawn owns, as a union of rectangles (empty = unprotected). It is both the
    /// anti-grief zone the generator emits and <b>the ground the room stands on</b> — the bounds every marker
    /// on it is held to, and what a footprint must lie inside (WX1/WX12). A
    /// plan-compiled spawn states the one rectangle of its piece; an author drawing a complex zone states
    /// several, and the room is framed on what they enclose. Tolerates a legacy single-object blob on read
    /// (see the converter).</summary>
    [System.Text.Json.Serialization.JsonConverter(typeof(RectListJsonConverter))]
    public List<PgmRectangle> Protection { get; init; } = new();

    /// <summary>Which way players face on arriving, in degrees. A hall opening on two walls faces the corner
    /// between them, so this is not a multiple of 90 on every board and no door is derivable from it.</summary>
    public double Yaw { get; init; }

    /// <summary>The doors the hall opens through, in the order they are cut — the door the team walks out of
    /// first. Where a piece meets the board on two sides it earns two
    /// (<c>WX6</c>). Empty leaves the room a door on the wall its yaw leans into.</summary>
    public List<StatedDoor> Doors { get; init; } = new();

    /// <summary>The house raised on the region, which the plan states and the author reshapes. Null leaves
    /// it to the default: one wing, the region inset by a block on every side and by up to the door gap in
    /// front of each door (WX1).</summary>
    public RoomHouse? House { get; init; }

    /// <summary>The house the room is raised as: <see cref="House"/> where it states a wing, else
    /// <see cref="RoomHouse.Default"/> opened wider on the side of each door it is cut with.</summary>
    public RoomHouse? Raised() => RoomHouse.Raised(House, Protection, [.. AskedDoors().Select(door => door.Edge).Distinct()], Point);

    /// <summary>Iron markers on the spawn's ground (fanned world points). Each resolves to a renewable iron
    /// cube standing clear of the room shell in the ring around it (WX8), or to an unplaceable marker that
    /// stamps nothing and is flagged at validation (WX9). Empty on hand-authored intents and on spawns whose
    /// iron rides <see cref="StructureIntent.IronCubes"/> instead.</summary>
    public List<Pt> Iron { get; init; } = new();

    /// <summary>The doors the hall opens through: the ones <see cref="Doors"/> states, in its order. An intent
    /// stating none gets one centred on the wall its yaw leans into — a yaw is one angle and a board is not
    /// obliged to have put a door there, so it answers one door rather than a door per wall.</summary>
    public IReadOnlyList<AskedDoor> AskedDoors()
    {
        var stated = StatedDoor.Asked(Doors);
        if (stated.Count > 0) return stated;
        var yaw = ((Yaw % 360) + 360) % 360 * Math.PI / 180;
        return Sides.Nearest(
            ((int)Math.Round(-Math.Sin(yaw)), (int)Math.Round(Math.Cos(yaw))), Sides.All)
            is { } edge ? [new AskedDoor(edge)] : [];
    }
}

/// <summary>The observer/default spawn point.</summary>
public sealed record ObserverIntent
{
    /// <summary>Where observers watch from.</summary>
    public Pt Point { get; init; }

    /// <summary>Which way they face on arriving, in degrees.</summary>
    public double Yaw { get; init; }
}

/// <summary>One objective wool: defended by <see cref="Owner"/> in its <see cref="Protection"/> region,
/// dispensed at <see cref="Spawn"/> (a point — the wool's <c>location</c> is the int-floored version), and
/// captured by the teams in <see cref="Monuments"/> (one each, the non-owners).</summary>
public sealed record WoolIntent
{
    /// <summary>The piece's id, unique among the intent's play pieces (<see cref="PlayIds"/>).</summary>
    public string Id { get; init; } = "";

    /// <summary>The stamps switched off for it (<see cref="StampSwitches"/>); null runs every one.</summary>
    [WordSet(typeof(StampSwitches))]
    public string[]? StampsOff { get; init; }

    /// <summary>Which layer's surface this stands on, or null for the top one. A stacked board has a surface
    /// per layer, and a thing stated for a hall lands on the deck roofing it unless it says which layer it
    /// meant.</summary>
    public string? Layer { get; init; }

    /// <summary>Which authored unit this is an image of, and which image — set by whoever fanned the orbit,
    /// carried through to the stamper, and recorded as the column's owner. The stamper cannot derive it: it
    /// receives an entry out of an already-fanned list and can only count.</summary>
    public StampId Stamp { get; init; }

    /// <summary>Whether this entry is a mirror image of the authored unit — set by whoever fanned the orbit
    /// (<c>Symmetry.Reflects</c>) and carried onto the room's frame (<c>RoomFrame.Reflected</c>). A reflection
    /// swaps left and right, so every choice the room's walls cannot centre is taken from the other hand and
    /// the image stamps as the mirror of the original. False on an entry nobody fanned.</summary>
    public bool Reflected { get; init; }

    /// <summary>The team that defends this wool, by id.</summary>
    public string Owner { get; init; } = "";
    /// <summary>Dye colour (slug, e.g. <c>light_blue</c>). Empty → defaults to the owner team's colour.</summary>
    public string Color { get; init; } = "";
    /// <summary>The region the wool room owns, as a union of rectangles — the same field a spawn carries
    /// under the same name, because it is the same thing. It is both the room region the generator emits and
    /// <b>the ground the cage stands on</b> (WX1/WX12). Empty until the author draws it (partial intent is
    /// tolerated, new-map-authoring.md §7): a roomless wool still generates its objective + monuments, just
    /// not the room region / spawner / room wiring. Tolerates a legacy single-object blob on read (see the
    /// converter).</summary>
    [System.Text.Json.Serialization.JsonConverter(typeof(RectListJsonConverter))]
    public List<PgmRectangle> Protection { get; init; } = new();
    /// <summary>Where the wool is dispensed. The objective's <c>location</c> is this floored to whole
    /// blocks.</summary>
    public Pt Spawn { get; init; }

    /// <summary>What the attackers take the wool from: a spawner at <see cref="Spawn"/>, or the chest standing
    /// there, which a scanned world holds and PGM refills, so no spawner is written for it. Null where nobody has
    /// stated one yet, which is a spawner.</summary>
    [WordSet(typeof(WoolSupplies))]
    public string? Supply { get; init; }

    /// <summary>Where it may be placed to score — one per capturing team, which is every team but the
    /// owner.</summary>
    public List<MonumentIntent> Monuments { get; init; } = new();

    /// <summary>The house raised on the region, which the plan states and the author reshapes. Null leaves
    /// it to the default: one wing, the region inset by a block on every side (WX1). A wool room names no
    /// door, so no side of it is opened wider than the rest.</summary>
    public RoomHouse? House { get; init; }

    /// <summary>The house the room is raised as: <see cref="House"/> where it states a wing, else
    /// <see cref="RoomHouse.Default"/>, which opens no side wider than the rest.</summary>
    public RoomHouse? Raised() => RoomHouse.Raised(House, Protection, [], Spawn);

    /// <summary>The doors the room opens through (WX6), already fanned: the plan states one where each land seam
    /// or build-zone edge meets the region. The exporter cuts the cage doors and lays the entrance redstone on
    /// exactly these. Empty takes one door, on the side of the region meeting the most ground
    /// (<see cref="Sketch.WoolDoors"/>).</summary>
    public List<StatedDoor> Doors { get; init; } = new();
}

/// <summary>
/// A door a room states: the wall it is cut in, named by the way it faces, and the point on that wall it is
/// centred on, in blocks. A door stating no point is centred on its wall.
/// </summary>
/// <param name="Edge">The way the wall faces, as an edge word (<c>-z</c>, <c>+z</c>, <c>-x</c>, <c>+x</c>).</param>
/// <param name="X">The point's x, or null for a door centred on its wall.</param>
/// <param name="Z">The point's z, stated with <paramref name="X"/>.</param>
[method: JsonConstructor]
public readonly record struct StatedDoor(
    [property: WordSet(typeof(EdgeWords))] string Edge,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? X = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? Z = null)
{
    /// <summary>A door centred on the wall facing <paramref name="edge"/>.</summary>
    public static StatedDoor Centred(Side edge) => new(edge.Word());

    /// <summary>A door on the wall facing <paramref name="edge"/>, centred on the point.</summary>
    public static StatedDoor At(Side edge, double x, double z) => new(edge.Word(), x, z);

    /// <summary>The door asked of a frame, or null where the edge names no wall. A point names the wall's block
    /// line too: the row or column just inside the edge it lies on.</summary>
    public AskedDoor? Asked()
    {
        if (SideWords.OfWord(Edge) is not { } edge) return null;
        if (X is not { } x || Z is not { } z) return new AskedDoor(edge);
        var across = edge.AlongX() ? z : x;
        return new AskedDoor(edge, edge.AlongX() ? x : z, (int)Math.Floor(edge.Positive() ? across - 1 : across));
    }

    /// <summary>The doors asked of a frame, in order, leaving out any whose edge names no wall.</summary>
    public static List<AskedDoor> Asked(IEnumerable<StatedDoor> doors) =>
        [.. doors.Select(door => door.Asked()).OfType<AskedDoor>()];

    /// <summary>The door moved by <paramref name="dx"/>, <paramref name="dz"/>.</summary>
    public StatedDoor Slid(double dx, double dz) => X is { } x && Z is { } z ? this with { X = x + dx, Z = z + dz } : this;

    /// <summary>The door on image <paramref name="step"/> of a symmetry about (<paramref name="centerX"/>,
    /// <paramref name="centerZ"/>): its point mapped, and its wall turned the way its outward step turns.</summary>
    public StatedDoor Fanned(string? mode, double centerX, double centerZ, int step) => Mapped(
        (x, z) => Symmetry.Point(x, z, mode, centerX, centerZ, step),
        edge =>
        {
            var (ox, oz) = edge.Outward();
            var (tx, tz) = Symmetry.Point(ox, oz, mode, 0, 0, step);
            return Sides.Nearest(((int)Math.Round(tx), (int)Math.Round(tz)), Sides.All) ?? edge;
        });

    /// <summary>The door carried by a map of points and a map of directions: its point through the one and the
    /// way its wall faces through the other.</summary>
    public StatedDoor Mapped(Func<double, double, (double X, double Z)> point, Func<Side, Side> facing)
    {
        if (SideWords.OfWord(Edge) is not { } edge) return this;
        var turned = facing(edge).Word();
        if (X is not { } x || Z is not { } z) return new StatedDoor(turned);
        var (mappedX, mappedZ) = point(x, z);
        return new StatedDoor(turned, mappedX, mappedZ);
    }
}

/// <summary>
/// A room's building, in the shape a dressed house takes: its wings, absolute, the style it wears, and where its
/// chests and monument seats stand. The first wing is the room — its pad, its chests and its monuments are laid
/// inside it — and the rest are building joined to it. A house stating no style wears the map's style for its
/// kind (<c>roomStyles</c>), and one stating no chests or seats has them where the room derives them.
/// </summary>
public sealed record RoomHouse
{
    /// <summary>The wings, the room first; each two opposite corners of the cells it covers, inclusive.</summary>
    public List<AuthoredWing> Wings { get; init; } = [];

    /// <summary>The house style it is stamped in: an object is the style, an explicit <c>null</c> is no building —
    /// the pad on open ground — and absent wears the map's. A bare element, because a nullable one reads the
    /// stated null as absent.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public JsonElement Style { get; init; }

    /// <summary>The cells a wool room's chest stacks stand on, each <c>[dx, dz]</c> from the first wing's lowest
    /// corner; absent stands one in each interior corner.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<int[]>? Chests { get; init; }

    /// <summary>The cells a spawn room's monument seats stand on, in the order its captured wools take them, each
    /// <c>[dx, dz]</c> from the first wing's lowest corner; absent seats them corners first, then along the back
    /// wall.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<int[]>? Monuments { get; init; }

    /// <summary>The chests and seats <paramref name="house"/> holds inside <paramref name="frame"/>, each where it
    /// states it, else where the room derives it, and the refusal a stated list raised
    /// (<see cref="RoomFrames.Interior"/>).</summary>
    public static RoomInterior Interior(RoomHouse? house, RoomFrame frame, out Finding? refusal) =>
        RoomFrames.Interior(frame, Offsets(house?.Chests), Offsets(house?.Monuments), out refusal);

    private static List<(int Dx, int Dz)>? Offsets(List<int[]>? cells) =>
        cells is null ? null : [.. cells.Where(cell => cell.Length == 2).Select(cell => (cell[0], cell[1]))];

    /// <summary>The house of one wing covering <paramref name="room"/>, max-exclusive.</summary>
    public static RoomHouse Over(PgmRectangle room) => new() { Wings = [Wing(room)] };

    /// <summary>The house a room stating none is raised as (WX1): one wing, <see cref="RoomFrames.DefaultFootprint"/>
    /// of a walled room over the rectangle round <paramref name="region"/>; null for a region of no rectangle.</summary>
    public static RoomHouse? Default(IReadOnlyList<PgmRectangle> region, IReadOnlyList<Side> doorEdges, Pt marker)
    {
        if (region.Count == 0) return null;
        var ground = RegionSpan.Around(region);
        var footprint = RoomFrames.DefaultFootprint(ground, doorEdges, marker.X, marker.Z, walled: true);
        return Over(new PgmRectangle(footprint.MinX, footprint.MinZ, footprint.MaxX, footprint.MaxZ));
    }

    /// <summary><paramref name="stated"/> where it holds a wing, else <see cref="Default"/> wearing the style it
    /// states.</summary>
    public static RoomHouse? Raised(RoomHouse? stated, IReadOnlyList<PgmRectangle> region, IReadOnlyList<Side> doorEdges, Pt marker) =>
        stated is { Wings.Count: > 0 } ? stated
        : Default(region, doorEdges, marker) is { } raised
            ? raised with { Style = stated?.Style ?? default, Chests = stated?.Chests, Monuments = stated?.Monuments }
            : null;

    /// <summary>The cells the first wing covers, max-exclusive — the room; null for a house with no wing.</summary>
    [JsonIgnore]
    public PgmRectangle? Room => Wings.Count == 0 ? null : RectOf(Wings[0]);

    /// <summary>The rectangle round every wing, max-exclusive; null for a house with no wing.</summary>
    [JsonIgnore]
    public PgmRectangle? Bounds => Wings.Count == 0 ? null : PgmRectangle.Around(Wings.Select(RectOf));

    /// <summary>The cells each wing covers, max-exclusive, the room first.</summary>
    public IEnumerable<PgmRectangle> Rects() => Wings.Select(RectOf);

    /// <summary>The same house with every wing's cells mapped by <paramref name="map"/>, each wing keeping what it
    /// states about itself, and every chest and seat it states carried with them: the block mapped as a cell of
    /// its own, and stated again from the mapped first wing's lowest corner.</summary>
    public RoomHouse Mapped(Func<PgmRectangle, PgmRectangle> map)
    {
        var moved = this with { Wings = [.. Wings.Select(wing => Wing(map(RectOf(wing))) with { Spec = wing.Spec })] };
        if (Room is not { } room || moved.Room is not { } image) return moved;
        List<int[]>? Carried(List<int[]>? cells) => cells is null ? null : [.. cells.Select(cell =>
        {
            if (cell.Length != 2) return cell;
            var mapped = map(new PgmRectangle(room.MinX + cell[0], room.MinZ + cell[1], room.MinX + cell[0] + 1, room.MinZ + cell[1] + 1));
            return new[]
            {
                (int)(Math.Floor((mapped.MinX + mapped.MaxX) / 2) - image.MinX),
                (int)(Math.Floor((mapped.MinZ + mapped.MaxZ) / 2) - image.MinZ),
            };
        })];
        return moved with { Chests = Carried(Chests), Monuments = Carried(Monuments) };
    }

    /// <summary>The cells a wing covers, max-exclusive; its corners are floored and inclusive.</summary>
    public static PgmRectangle RectOf(AuthoredWing wing)
    {
        var corners = PgmRectangle.Spanning(Math.Floor(wing.Corners[0][0]), Math.Floor(wing.Corners[0][1]),
            Math.Floor(wing.Corners[1][0]), Math.Floor(wing.Corners[1][1]));
        return corners with { MaxX = corners.MaxX + 1, MaxZ = corners.MaxZ + 1 };
    }

    private static AuthoredWing Wing(PgmRectangle cells) =>
        new([[cells.MinX, cells.MinZ], [cells.MaxX - 1, cells.MaxZ - 1]]);
}

/// <summary>A capture point: the team that captures this wool, and where they place it.</summary>
public sealed record MonumentIntent
{
    /// <summary>Which layer's surface this stands on, or null for the top one. A stacked board has a surface
    /// per layer, and a thing stated for a hall lands on the deck roofing it unless it says which layer it
    /// meant.</summary>
    public string? Layer { get; init; }

    /// <summary>The team that captures the wool here, by id.</summary>
    public string Team { get; init; } = "";

    /// <summary>The block the wool is placed on.</summary>
    public Pt Location { get; init; }
}

/// <summary>
/// One destroyable (DTM) objective: the <see cref="Materials"/> blocks of a <see cref="Style"/> structure
/// standing over <see cref="Anchor"/>, defended by <see cref="Owner"/> and broken by every other team.
/// <para>The structure parameters are already resolved here — the plan's optional fields are defaulted by the
/// compiler, so a consumer never re-decides them. <see cref="Anchor"/> is the marker column, not the
/// structure's corner: the box is centred on it and floats <see cref="Float"/> blocks above the surface its
/// footprint spans, so its Y is a function of the terrain rather than an authored number.</para>
/// <para><see cref="Anchor"/>.Y carries the plan's flat nominal height (or the global surface, for a marker
/// placed with no piece) purely as information for a caller with no built world to read yet; it is never
/// authoritative and no consumer downstream of the world build may read it. <see cref="Box"/>.MinY, once the world is built, is the real answer — resolved by
/// <c>WorldBuilder</c> from the terrain actually built under the column, plus
/// <see cref="Float"/> — and the only place a compiled-but-unbuilt intent's height claim should be trusted at
/// all is that it names the right ground column (Anchor.X/Z), not the right ground level.</para>
/// <para>A <see cref="Grounded"/> goal states its height instead: Anchor.Y is its box's floor, and the stamper
/// reads it.</para>
/// </summary>
public sealed record DestroyableIntent
{
    /// <summary>The piece's id, unique among the intent's play pieces (<see cref="PlayIds"/>).</summary>
    public string Id { get; init; } = "";

    /// <summary>The stamps switched off for it (<see cref="StampSwitches"/>); null runs every one.</summary>
    [WordSet(typeof(StampSwitches))]
    public string[]? StampsOff { get; init; }

    /// <summary>Which layer's surface this stands on, or null for the top one. A stacked board has a surface
    /// per layer, and a thing stated for a hall lands on the deck roofing it unless it says which layer it
    /// meant.</summary>
    public string? Layer { get; init; }

    /// <summary>Which authored unit this is an image of, and which image — set by whoever fanned the orbit,
    /// carried through to the stamper, and recorded as the column's owner. The stamper cannot derive it: it
    /// receives an entry out of an already-fanned list and can only count.</summary>
    public StampId Stamp { get; init; }

    /// <summary>The DEFENDING team — the same meaning as <see cref="WoolIntent.Owner"/>.</summary>
    public string Owner { get; init; } = "";
    /// <summary>Required by PGM, which rejects a nameless destroyable; the compiler auto-names from the owner
    /// and index rather than pushing the burden to the author.</summary>
    public string Name { get; init; } = "";

    /// <summary>What the goal is called in a sentence about it (<see cref="PlayIds.GoalName"/>).</summary>
    [JsonIgnore] public string GoalName => PlayIds.GoalName(Id, Name, Owner);

    /// <summary>The preset: pillar-1|2|3 · cube-3 · cube-4 · block.</summary>
    public string Style { get; init; } = DestroyableStyles.Slug(ObjectiveDefaults.Style);

    /// <summary>The cuboid the monument is, in blocks along each axis, centred on <see cref="Anchor"/>. Absent is
    /// its preset's size, and a <c>block</c> has none of its own, so a block states one.</summary>
    public BlockSize? Size { get; init; }

    /// <summary>The bedrock core inside it, centred as the monument is, which <see cref="Materials"/> does not
    /// name. Absent is its preset's, a cube's DT2 core or solid for every other preset; a size of 0 is
    /// solid.</summary>
    public BlockSize? Core { get; init; }

    /// <summary>The monument's extent in blocks: the stated <see cref="Size"/>, or the preset's, and the default
    /// preset's for a style the studio does not know, which is refused on its own.</summary>
    [JsonIgnore]
    public BlockSize Extent => ObjectiveFootprint.Destroyable(Preset, Size);

    /// <summary>The bedrock core the stamper fills, or null for a solid monument.</summary>
    [JsonIgnore]
    public BlockSize? BedrockCore => ObjectiveFootprint.BedrockCore(Preset, Core);

    private DestroyableStyle Preset => DestroyableStyles.TryParse(Style, out var style) ? style : ObjectiveDefaults.Style;
    /// <summary>A PGM material match — the goal is these blocks, not the region that holds them.</summary>
    public string Materials { get; init; } = ObjectiveDefaults.Materials;

    /// <summary>Whether the defending team may put a broken block back. Off by the studio's own ruling
    /// (<see cref="ObjectiveDefaults.Repairable"/>): obsidian the attacker drops is obsidian the defender
    /// picks up, and a monument rebuilt as fast as it is broken is not a goal.</summary>
    public bool Repairable { get; init; } = ObjectiveDefaults.Repairable;

    /// <summary>Whether the monument is a seal: a barricade in the way to a wool room that players break part of
    /// to get past. The walk over the built board passes a seal's blocks and stops at every other monument's,
    /// so absent is closed.</summary>
    public bool Seal { get; init; }

    /// <summary>Whether the monument stands on or in the ground: its lowest course is <see cref="Anchor"/>.Y,
    /// whatever ground is there, and it floats nothing. The stamper lays it over the ground inside its box, with
    /// no plate or chest, and the float check does not ask it.</summary>
    public bool Grounded { get; init; }

    /// <summary>The marker column. The structure is centred on it and floats above the terrain, so no Y is
    /// authored, except on a <see cref="Grounded"/> goal, whose Y is its lowest course.</summary>
    public Pt Anchor { get; init; }
    /// <summary>Blocks of air between the ground the world build solves under <see cref="Anchor"/>'s column and
    /// the structure's underside — an offset over the ground as built, not the plan's flat nominal
    /// surface.</summary>
    public int Float { get; init; } = ObjectiveDefaults.DestroyableFloat;

    /// <summary>
    /// The structure's resolved block volume — filled by the world-export path, which is the only place that
    /// knows the terrain the box floats over. Null on an intent that has not been through it.
    /// <para>The generator emits this box verbatim as the destroyable's <c>&lt;region&gt;</c>, so the goal's
    /// blocks and the region that scopes them come from the one box the stamper used (OB8). Deriving the
    /// region independently is how a region misses its structure and PGM yields a silent zero-health
    /// goal.</para>
    /// </summary>
    public BlockCuboid? Box { get; init; }
}

/// <summary>
/// One core (DTC) objective: an obsidian casing enclosing lava, defended by <see cref="Owner"/> and breached
/// by every other team. The destroyable's shape with the casing's own knobs.
/// <para>The material is not a knob: obsidian is effectively universal in the corpus (DC1), and PGM defaults
/// to it, so the generator emits no <c>material</c> attribute at all.</para>
/// <para><see cref="Float"/> and <see cref="Leak"/> are one knob (DC2) — together they state how far players
/// must dig under the core to make its lava leak (<see cref="DigDepth"/>). Neither means anything alone.</para>
/// <para><see cref="Anchor"/>.Y is informational only, the same as a destroyable's
/// (<see cref="DestroyableIntent"/>) — the casing's real floor is <see cref="Box"/>.MinY, resolved from the
/// terrain the world build actually solved under the column plus <see cref="Float"/>.</para>
/// </summary>
public sealed record CoreIntent
{
    /// <summary>The piece's id, unique among the intent's play pieces (<see cref="PlayIds"/>).</summary>
    public string Id { get; init; } = "";

    /// <summary>The stamps switched off for it (<see cref="StampSwitches"/>); null runs every one.</summary>
    [WordSet(typeof(StampSwitches))]
    public string[]? StampsOff { get; init; }

    /// <summary>Which layer's surface this stands on, or null for the top one. A stacked board has a surface
    /// per layer, and a thing stated for a hall lands on the deck roofing it unless it says which layer it
    /// meant.</summary>
    public string? Layer { get; init; }

    /// <summary>Which authored unit this is an image of, and which image — set by whoever fanned the orbit,
    /// carried through to the stamper, and recorded as the column's owner. The stamper cannot derive it: it
    /// receives an entry out of an already-fanned list and can only count.</summary>
    public StampId Stamp { get; init; }

    /// <summary>The DEFENDING team. Emitted as the XML's <c>team</c> attribute, not <c>owner</c> — a PGM
    /// inconsistency we mirror in the XML while naming the field for what it means.</summary>
    public string Owner { get; init; } = "";
    /// <summary>Optional: PGM auto-names a core per team, unlike a destroyable, which it rejects nameless.</summary>
    public string Name { get; init; } = "";

    /// <summary>What the goal is called in a sentence about it (<see cref="PlayIds.GoalName"/>).</summary>
    [JsonIgnore] public string GoalName => PlayIds.GoalName(Id, Name, Owner);

    /// <summary>The marker column. The casing is centred on it and floats above the terrain, so no Y is authored.</summary>
    public Pt Anchor { get; init; }
    /// <summary>The lava's own footprint, in blocks (2–5). A core is stated by its <b>interior</b> rather
    /// than by a casing size and a wall thickness: those are two numbers that can disagree, and an author
    /// who typed a 5 against a 3 got a solid block of obsidian nothing could leak. The casing follows.</summary>
    public int Lava { get; init; } = ObjectiveDefaults.CoreLava;

    /// <summary>How many courses of lava stand inside it (2–5).</summary>
    public int LavaHeight { get; init; } = ObjectiveDefaults.CoreLavaHeight;

    /// <summary>Omit the cap layer so the lava reaches the casing rim.</summary>
    public bool OpenTop { get; init; }

    /// <summary>The casing's width and depth, in blocks — the lava walled on both sides.</summary>
    [JsonIgnore] public int Size => ObjectiveDefaults.CoreCasing(Lava, LavaHeight, OpenTop).Size;

    /// <summary>Its height: the lava's courses, its floor, and the cap where there is one.</summary>
    [JsonIgnore] public int Height => ObjectiveDefaults.CoreCasing(Lava, LavaHeight, OpenTop).Height;

    /// <summary>How thick its wall is. Fixed rather than authored — the lava footprint is measured inside
    /// it, so a second thickness knob would only be a way of contradicting the first number.</summary>
    [JsonIgnore] public int Shell => ObjectiveDefaults.CoreShell;
    /// <summary>Blocks of air between the ground the world build solves under <see cref="Anchor"/>'s column and
    /// the casing's underside — an offset over the ground as built, not the plan's flat nominal surface.
    /// Pairs with <see cref="Leak"/> (DC2).</summary>
    public int Float { get; init; } = ObjectiveDefaults.CoreFloat;

    /// <summary>How far the lava must fall below the casing to count as leaked. Together with
    /// <see cref="Float"/> it says how far players must dig — <c>max(0, leak − float)</c>.</summary>
    public int Leak { get; init; } = ObjectiveDefaults.CoreLeak;

    /// <summary>The casing's resolved block volume — filled by the world-export path, the only place that
    /// knows the terrain it floats over. The generator emits it verbatim as the core's <c>&lt;region&gt;</c>,
    /// so the blocks and the region scoping them come from the one box the stamper used (OB8). Null on an
    /// intent that has not been through the world build.</summary>
    public BlockCuboid? Box { get; init; }

    /// <summary>How many blocks players must dig into the terrain under the core before its lava can leak.
    /// Zero when breaching the casing is enough on its own.</summary>
    public int DigDepth => ObjectiveDefaults.DigDepth(Leak, Float);
}

/// <summary>
/// One capture point (CP/KotH): a pad of ground, square or round, a team owns by standing on it, paying out score for
/// as long as it holds. <c>docs/pgm/control-points.md</c> is the contract; what a board should look like is
/// the author's and is in <c>docs/gameplay/approaches.md</c>.
///
/// <para><b>It has no owner, and that is the difference from every other objective here.</b> A wool, a
/// destroyable and a core each belong to a team and are fanned by team; a point belongs to nobody and is
/// fanned by <em>position</em>. A point standing at the board's centre of symmetry is its own orbit image
/// and stays one point; one off the centre becomes as many as the symmetry has images.</para>
///
/// <para>The name, the anchor, the size, the shape, the points, the capture time and the capture mode are the
/// knobs. The rest of what PGM will read off the point — that it is not <c>required</c>, that it keeps partial
/// progress, passes through a neutral state, shows its progress and gives a crowd no bonus — is the studio's
/// one convention, written the same on every board by <see cref="ControlPointGenerator"/>. <c>required</c>
/// especially is not a knob: PGM defaults it to true, and a point that keeps that default ends the match for
/// whoever first captures it.</para>
/// </summary>
public sealed record ControlPointIntent
{
    /// <summary>The piece's id, which the piece route finds it by.</summary>
    public string Id { get; init; } = "";

    /// <summary>The stamps switched off for it (<see cref="StampSwitches"/>); null runs every one.</summary>
    [WordSet(typeof(StampSwitches))]
    public string[]? StampsOff { get; init; }

    /// <summary>Which layer's surface this stands on, or null for the top one. A stacked board has a surface
    /// per layer, and a thing stated for a hall lands on the deck roofing it unless it says which layer it
    /// meant.</summary>
    public string? Layer { get; init; }

    /// <summary>Which authored unit this is an image of, and which image — set by whoever fanned the orbit
    /// and carried through to the stamper, which receives an already-fanned list and can only count.</summary>
    public StampId Stamp { get; init; }

    /// <summary>What the sidebar calls it. Empty lets PGM name it: "Hill", "Hill 2", "Hill 3", off one
    /// counter running across the document — which is a better default than anything invented here, so an
    /// unnamed point is left unnamed rather than given a name the author never chose.</summary>
    public string Name { get; init; } = "";

    /// <summary>The marker column the pad is centred on. No Y: the pad is cut into whatever ground the world
    /// build solves under it, so its height is the terrain's answer rather than the author's.</summary>
    public Pt Anchor { get; init; }

    /// <summary>The pad's side, or a disc's diameter, in blocks, and bounded by
    /// <see cref="ObjectiveDefaults.MinControlPointSize"/>/<see cref="ObjectiveDefaults.MaxControlPointSize"/>.</summary>
    public int Size { get; init; } = ObjectiveDefaults.ControlPointSize;

    /// <summary>What the pad is laid as (<see cref="ControlPointShapes"/>): a square of <see cref="Size"/> a side,
    /// or a disc of that diameter, captured inside a cylinder over it.</summary>
    [WordSet(typeof(ControlPointShapes))]
    public string Shape { get; init; } = ControlPointShapes.Square;

    /// <summary>What holding it pays its owner, per second.</summary>
    public double Points { get; init; } = ObjectiveDefaults.ControlPointPoints;

    /// <summary>How long a team must hold it alone to take it, as a PGM duration. A touch point is taken in
    /// <see cref="ObjectiveDefaults.TouchCaptureTime"/> whatever this says.</summary>
    public string CaptureTime { get; init; } = ObjectiveDefaults.ControlPointCaptureTime;

    /// <summary>How it is taken (<see cref="CaptureModes"/>): held alone for the capture time, or touched.</summary>
    [WordSet(typeof(CaptureModes))]
    public string CaptureMode { get; init; } = CaptureModes.Hold;

    /// <summary>The pad's resolved block course — one block tall, filled by the world-export path, the only
    /// place that knows the terrain it was cut into. The generator emits it as the point's progress display
    /// region, so the blocks PGM recolours are the blocks the stamper laid (OB8).</summary>
    public BlockCuboid? PadBox { get; init; }

    /// <summary>The resolved volume a player stands in to hold it — the pad's footprint and the air over it.
    /// Emitted verbatim as the capture region.</summary>
    public BlockCuboid? CaptureBox { get; init; }

    /// <summary>The resolved box of the sky marker over the pad, filled by the world-export path once the
    /// board's build ceiling is known. The generator emits it as the point's <b>owner</b> display region, so
    /// the marker is white while the point is neutral and takes the holder's dye the moment it is captured —
    /// which is what makes a marker on a goal nobody owns mean something.</summary>
    public BlockCuboid? MarkerBox { get; init; }
}

/// <summary>How long a match runs, and what decides it when the clock runs out (<c>docs/pgm/match.md</c>).</summary>
public sealed record TimeLimitIntent
{
    /// <summary>How long the match runs, as PGM writes a duration: <c>10m</c>, <c>8m30s</c>. Empty states no
    /// time limit.</summary>
    public string Duration { get; init; } = "";

    /// <summary>What decides the match when the time runs out (<see cref="TimeResults"/>).</summary>
    [WordSet(typeof(TimeResults))]
    public string Result { get; init; } = TimeResults.Default;
}

/// <summary>How the dead come back (<c>docs/pgm/match.md</c>).</summary>
public sealed record RespawnIntent
{
    /// <summary>The least wait after death, as PGM writes a duration; empty for PGM's two seconds.</summary>
    public string Delay { get; init; } = "";

    /// <summary>Whether the dead come back on their own once the wait is over, rather than on a click.</summary>
    public bool Auto { get; init; }

    /// <summary>Whether the dead watch the match while they wait.</summary>
    public bool Spectate { get; init; }
}

/// <summary>
/// One flag (<c>docs/pgm/flags.md</c>). A flag nobody owns is King of the Flag's: it pays
/// <see cref="PointsRate"/> a second to whichever team carries it, starting at its first post and coming back to
/// one of them at random. A flag a <see cref="Team"/> owns is Capture the Flag's: it stands at that team's base,
/// every other team may carry it off, and a team scores by bringing it into its own <see cref="Net"/>.
/// </summary>
public sealed record FlagIntent
{
    /// <summary>What the sidebar calls it. Empty names a team's flag for the team, and nobody's "Flag".</summary>
    public string Name { get; init; } = "";

    /// <summary>The team defending it; empty for a flag nobody owns.</summary>
    public string Team { get; init; } = "";

    /// <summary>The banner's dye, and the flag's colour; null for its team's colour, or white.</summary>
    public string? Color { get; init; }

    /// <summary>The places it stands at, the first where it starts. At least one, and every one walkable to.</summary>
    public List<FlagPostIntent> Posts { get; init; } = new();

    /// <summary>What carrying it pays, per second; null for <see cref="ObjectiveDefaults.FlagPointsRate"/> on a flag
    /// nobody owns and nothing on a team's.</summary>
    public double? PointsRate { get; init; }

    /// <summary>What carrying it does to the carrier (<see cref="FlagCarriers"/>); null for
    /// <see cref="FlagCarriers.Lowered"/> on a flag nobody owns and <see cref="FlagCarriers.None"/> on a team's.</summary>
    [WordSet(typeof(FlagCarriers))]
    public string? Carrier { get; init; }

    /// <summary>The hearts a <see cref="FlagCarriers.Lowered"/> or <see cref="FlagCarriers.Boost"/> carrier has
    /// while carrying it. A boost raises health two hearts at a time, so it takes the even number at or over
    /// this above ten.</summary>
    public int CarrierHearts { get; init; } = ObjectiveDefaults.FlagCarrierHearts;

    /// <summary>How long it lies where it was dropped before it goes home, as PGM writes a duration; null for
    /// <see cref="ObjectiveDefaults.FlagRecoverTime"/> on a team's flag and PGM's 30 seconds on nobody's.</summary>
    public string? RecoverTime { get; init; }

    /// <summary>On a team's flag, the blocks its team brings another team's flag into to capture it, inclusive;
    /// null for a box round the flag's first post.</summary>
    public BlockCuboid? Net { get; init; }

    /// <summary>On a team's flag, when its team may capture in its net (<see cref="FlagCaptures"/>); null for
    /// <see cref="FlagCaptures.Anytime"/>.</summary>
    [WordSet(typeof(FlagCaptures))]
    public string? Capture { get; init; }

    /// <summary>Whether a team owns it.</summary>
    [JsonIgnore]
    public bool Owned => Team.Length > 0;

    /// <summary>What carrying it pays, per second, once the defaults are applied.</summary>
    [JsonIgnore]
    public double PaysPerSecond => PointsRate ?? (Owned ? 0 : ObjectiveDefaults.FlagPointsRate);

    /// <summary>What carrying it does, once the defaults are applied.</summary>
    [JsonIgnore]
    public string CarrierEffect => Carrier ?? (Owned ? FlagCarriers.None : FlagCarriers.Lowered);

    /// <summary>The banner's dye: the flag's own, else its team's colour as a dye, else white.</summary>
    public string BannerColor(IEnumerable<TeamDef>? teams) =>
        Color is { Length: > 0 } color ? color
        : Owned && teams?.FirstOrDefault(team => IntentNaming.TeamId(team.Id) == IntentNaming.TeamId(Team)) is { } owner
            ? BlockColors.Normalize(owner.Color).Replace('_', ' ')
            : "white";
}

/// <summary>
/// A zone: a region with rules of its own (<c>docs/pgm/zones.md</c>). What it leaves unsaid it leaves alone, so a
/// zone that states nothing but a kit gives the kit and changes nothing else.
/// </summary>
public sealed record ZoneIntent
{
    /// <summary>What the map calls the zone; its region is <c>zone-</c> and this.</summary>
    public string Id { get; init; } = "";

    /// <summary>The rects it covers, unioned.</summary>
    public List<PgmRectangle> Area { get; init; } = new();

    /// <summary>The team it belongs to, or empty for none. A team's zone fans by team under a symmetry, and is what
    /// <see cref="ZoneEntries.Team"/> lets in.</summary>
    public string Team { get; init; } = "";

    /// <summary>Who may walk in (<see cref="ZoneEntries"/>).</summary>
    [WordSet(typeof(ZoneEntries))]
    public string Enter { get; init; } = ZoneEntries.Anyone;

    /// <summary>What a player turned away at its edge is told.</summary>
    public string EnterMessage { get; init; } = "";

    /// <summary>Whether a block may be placed in it.</summary>
    public bool Place { get; init; } = true;

    /// <summary>Whether a block may be broken in it.</summary>
    public bool Break { get; init; } = true;

    /// <summary>What a player refused an edit is told.</summary>
    public string EditMessage { get; init; } = "";

    /// <summary>Whether a player inside may be hurt.</summary>
    public bool Harm { get; init; } = true;

    /// <summary>The kit given to whoever is inside, by id, or empty for none.</summary>
    public string Kit { get; init; } = "";
}

/// <summary>
/// One score box: the blocks a player of <see cref="Team"/> walks into to pay it <see cref="Points"/>, filtered to
/// that team, and — where <see cref="Home"/> — a portal on the same blocks landing the scorer on their team's
/// spawn point, facing the way it faces (<c>docs/pgm/score-boxes.md</c> §4).
/// </summary>
public sealed record ScoreBoxIntent
{
    /// <summary>The team the box scores for.</summary>
    public string Team { get; init; } = "";

    /// <summary>The blocks the box covers, inclusive.</summary>
    public BlockCuboid Box { get; init; }

    /// <summary>What entering the box pays the team.</summary>
    public int Points { get; init; } = ObjectiveDefaults.ScoreBoxPoints;

    /// <summary>Whether entering the box sends the scorer to their spawn point.</summary>
    public bool Home { get; init; } = true;
}

/// <summary>One place a flag stands at: where the banner is, and the way it faces.</summary>
public sealed record FlagPostIntent
{
    /// <summary>Which layer's surface this stands on, or null for the top one.</summary>
    public string? Layer { get; init; }

    /// <summary>Which authored post this is an image of, and which image — set by whoever fanned the orbit.</summary>
    public StampId Stamp { get; init; }

    /// <summary>What the sidebar calls the post.</summary>
    public string Name { get; init; } = "";

    /// <summary>The point the flag stands at: the block its banner is in, at the block's centre.</summary>
    public Pt At { get; init; }

    /// <summary>Which way the banner faces, in degrees, or null for the way it stands in the world.</summary>
    public double? Yaw { get; init; }

    /// <summary>The block the post's banner was stood in — filled by the world-export path, the only place that
    /// knows the ground under the post. The flag's post point is the centre of it, so the banner PGM looks for
    /// and the point it looks at are the one block. Null on an intent that has not been through the build.</summary>
    public BlockCuboid? BannerBox { get; init; }
}

/// <summary>
/// One shop the board sells from: a menu with at least one category in it, and the keeper that opens it.
///
/// <para><b>It has no position, and that is deliberate.</b> Every other thing on this intent says where it
/// goes; a shop is a catalogue rather than a place, and where it is <em>opened</em> is the keeper's answer —
/// which the studio derives from the spawns rather than taking from the author
/// (<see cref="ShopkeeperIntent"/>). An author who wants a keeper somewhere else has no way to say so yet,
/// and the board on `BACKLOG.md` says which task that is.</para>
/// </summary>
public sealed record ShopIntent
{
    /// <summary>The id every reference to this shop uses — a keeper's <c>shop</c>, and an
    /// <c>&lt;open-shop&gt;</c> action's. Required.</summary>
    public string Id { get; init; } = "";

    /// <summary>The menu's title. Empty lets PGM show the id, which is what it falls back to.</summary>
    public string Name { get; init; } = "";

    /// <summary>The tabs, in the order the menu draws them. PGM requires at least one, and a shop that
    /// states none is left out rather than written as a menu that cannot open.</summary>
    public List<ShopCategoryIntent> Categories { get; init; } = new();

    /// <summary>The keeper that opens it. Null is a shop with no keeper — legal, and what a board that opens
    /// its shop some other way states.</summary>
    public ShopkeeperIntent? Keeper { get; init; }
}

/// <summary>One tab of a shop: what selects it, and what is in it.</summary>
public sealed record ShopCategoryIntent
{
    /// <summary>The tab's id. Required by PGM, and unique within the shop.</summary>
    public string Id { get; init; } = "";

    /// <summary>The material of the stack drawn in the category row. Required: PGM refuses a category with
    /// no item on it.</summary>
    public string Material { get; init; } = "";

    /// <summary>What the tab is called, which is the icon's display name. Empty leaves the stack unnamed and
    /// the menu shows the material.</summary>
    public string Name { get; init; } = "";

    /// <summary>What is in the tab, in the order the menu draws them — seven to a row, at most
    /// twenty-eight, which is PGM's own cap.</summary>
    public List<ShopItemIntent> Items { get; init; } = new();
}

/// <summary>One price in one currency, and the colour the menu draws it in.</summary>
/// <param name="Price">How many of <paramref name="Currency"/> a purchase costs. Zero is free.</param>
/// <param name="Currency">The material paid in. Empty is only legal at a zero price.</param>
/// <param name="Color">The chat colour the price is drawn in, as a colour <b>name</b>. Empty takes PGM's
/// gold, which is what 581 of the corpus's 907 icons leave it at.</param>
[method: JsonConstructor]
public readonly record struct ShopPaymentIntent(int Price, string Currency, string Color = "");

/// <summary>
/// One thing to buy: the stack, what it costs, and what buying it does.
///
/// <para><b>A price is a list, because PGM takes every entry in it.</b> Two payments are a cost in two
/// currencies <em>at once</em> rather than a choice between them, which is the upgrade ladder — a tier costs
/// the previous tier plus a coin, so buying the diamond pickaxe consumes the gold one. PGM refuses two
/// payments in one currency, since its affordability check walks the storage slots once per payment.</para>
///
/// <para><b><see cref="Action"/> empty is the ordinary icon and not a missing value.</b> An icon with no
/// action <em>is</em> its stack: PGM hands it over as an item kit and marks it stackable, so shift-buying
/// takes as many as a stack holds. An icon that names one is not stackable whatever the action does, because
/// running it twice need not mean twice as much.</para>
/// </summary>
public sealed record ShopItemIntent
{
    /// <summary>The stack's material — the whole of what the buyer receives on an icon with no
    /// <see cref="Action"/>, and the icon the menu draws either way. Required.</summary>
    public string Material { get; init; } = "";

    /// <summary>How many of it a purchase hands over.</summary>
    public int Amount { get; init; } = 1;

    /// <summary>What it is called in the menu. Empty leaves the stack unnamed.</summary>
    public string Name { get; init; } = "";

    /// <summary>What it costs. Empty, or every price zero, is free — which is what PGM makes of an icon
    /// stating no payment at all.</summary>
    public List<ShopPaymentIntent> Payments { get; init; } = new();

    /// <summary>What buying it does, as a feature id — an action or a kit, which PGM resolves through one
    /// lookup against one namespace, so this is the one field for both spellings. Empty hands over the stack.
    ///
    /// <para>It is a <b>reference</b>, and PGM refuses at load a map whose references do not resolve. The
    /// studio authors no <c>&lt;actions&gt;</c> block, so an id here means a document that declares an
    /// <c>&lt;include&gt;</c> defining it — and <c>SH1</c> is the complaint when it does not.</para></summary>
    public string Action { get; init; } = "";

    /// <summary>Whether the stack is dyed to the buyer's team — the blocks a team builds with.</summary>
    public bool TeamColor { get; init; }
}

/// <summary>
/// The keeper that opens a shop: what it is called, what it is, and where it stands.
///
/// <para><b>A keeper that says nothing about where it stands gets one per team spawn</b> —
/// <see cref="ShopGenerator"/> puts it on the spawn's own floor beside the point players arrive on, because
/// that is where a keeper a whole team has to reach belongs and because a plan-compiled intent carries no
/// other place that is reliably indoors, level and the team's own. A keeper that <em>does</em> state one
/// stands there, once: a shop building in the middle of a board is one shop for everybody, not a villager
/// per spawn.</para>
///
/// <para>Where it stands is stated in either of PGM's two spellings, the same pair
/// <see cref="Domain.Shopkeeper"/> reads back — coordinates, or the id of a region to stand in.
/// <see cref="At"/> wins where a keeper carries both, because a coordinate resolves on its own and a region
/// id is a reference that has to be found.</para>
///
/// <para>PGM spawns the entity itself and freezes it, so the studio writes no blocks and no entity data for
/// one — the keeper is entirely the XML.</para>
/// </summary>
public sealed record ShopkeeperIntent
{
    /// <summary>The label floating over it. Empty lets PGM label it with the shop's id.</summary>
    public string Name { get; init; } = "";

    /// <summary>What to spawn, as a Bukkit entity type. Empty takes PGM's villager, which is what 222 of the
    /// corpus's 298 keepers are.</summary>
    public string Mob { get; init; } = "";

    /// <summary>The block it stands on. Null derives a place per team spawn; stated, it is the one place and
    /// the studio writes one keeper. The coordinates are moved to the block's centre, because PGM spawns the
    /// entity exactly where the point says and a whole number leaves half of it in the next block.</summary>
    public Pt? At { get; init; }

    /// <summary>The region it stands in, for a board that would rather name a place than measure one. Empty
    /// is a keeper placed by <see cref="At"/> or by the spawn derivation. The id has to be one the document
    /// holds — PGM resolves it at load and refuses the map when it cannot (<c>SH1</c>).</summary>
    public string Region { get; init; } = "";

    /// <summary>Which way it faces, in degrees. Null leaves the facing to PGM on a stated place, and takes
    /// the derived one — looking back at the spawn point — on a derived place.</summary>
    public double? Yaw { get; init; }

    /// <summary>Whether this keeper names its own place rather than taking one per team spawn.</summary>
    [JsonIgnore] public bool Stands => At is not null || Region.Trim().Length > 0;
}

/// <summary>One stack a <see cref="SpawnerIntent"/> drops, every time it fires.</summary>
/// <param name="Material">The block or item name, optionally <c>:data</c>. Required.</param>
/// <param name="Amount">How many of it lands per drop.</param>
[method: JsonConstructor]
public readonly record struct SpawnerDrop(string Material, int Amount = 1);

/// <summary>
/// A generator: a place that drops items on a clock while somebody is near enough to collect them, and the
/// only thing on a studio-authored board that mints a currency a spawn kit does not carry.
///
/// <para><b>It states a place, and the generator mints the three regions around it</b> — where the stack
/// lands, how near a player has to be standing for the clock to run, and the ground nobody may build in or
/// dig out. PGM's element names the first two by region id rather than taking coordinates, and the third is
/// an apply rule over a region of its own, so a spawner naming them itself would be naming something the
/// intent cannot define.</para>
/// </summary>
public sealed record SpawnerIntent
{
    /// <summary>What to call it. The regions are minted from this — <c>&lt;id&gt;-drop</c> and
    /// <c>&lt;id&gt;-reach</c> — so it has to be unique among the board's spawners. Required.</summary>
    public string Id { get; init; } = "";

    /// <summary>The block the stack lands on. The coordinates are moved to the block's centre, so a drop
    /// falls in the middle of a block rather than on a corner.</summary>
    public Pt At { get; init; }

    /// <summary>How near a player must be standing, in blocks, for the clock to run — the radius of the
    /// cylinder minted as PGM's <c>player-region</c>, based at the drop and <see cref="ReachHeight"/>
    /// tall. A generator nobody is near does not fill the ground it stands on with what nobody collected.</summary>
    public double Reach { get; init; } = TypicalReach;

    /// <summary>The side, in blocks, of the square nobody may build in or dig out around the drop — what
    /// stops a player mining the block the stack lands on or walling the generator in. Zero writes no
    /// protection, for a board that holds the ground some other way.</summary>
    public int Protect { get; init; } = TypicalProtection;

    /// <summary>How long between drops, as a PGM duration (<c>30s</c>, <c>1m</c>).</summary>
    public string Delay { get; init; } = MedianDelay;

    /// <summary>How many of its drops may lie uncollected at once — what stops an unattended generator
    /// carpeting the ground. Null states nothing and takes PGM's own default.</summary>
    public int? MaxEntities { get; init; } = TypicalMaxEntities;

    /// <summary>What it drops, every entry every time. A spawner stating none is left out rather than written
    /// as a generator that produces nothing.</summary>
    public List<SpawnerDrop> Drops { get; init; } = new();

    /// <summary>The block the stack lands on, laid into the floor under the drop as a
    /// <see cref="PadUse.Marker"/> pad — one block where <see cref="At"/> is a block's centre, the four it
    /// corners where <see cref="At"/> is a grid line. A generator is a place before it is a clock, and the
    /// pad is what says so on the ground.
    ///
    /// <para>Stated as a material name, optionally <c>:data</c>. Empty lays nothing, for a board that has
    /// already built the ground the stack falls on.</para></summary>
    public string Pad { get; init; } = "";

    /// <summary>The median delay of the 276 corpus spawners that drop one of the eight commonest shop
    /// currencies, whose rates run from one second to a minute.</summary>
    public const string MedianDelay = "10s";

    /// <summary>The modal cap on those same 276 — 54 state five, 44 state eight, and 40 state none.</summary>
    public const int TypicalMaxEntities = 5;

    /// <summary>The modal radius of the corpus's cylindrical player-regions (41 of 162 state five, then three
    /// and two), and what <c>ctw/mame_i_shrunk_the_pvpers</c> keeps its gold-nugget generators at.</summary>
    public const double TypicalReach = 5;

    /// <summary>How tall the reach cylinder stands over the drop — the modal height of those same cylinders,
    /// 57 of 162. A reach is about standing near the generator rather than about being anywhere above
    /// it.</summary>
    public const int ReachHeight = 3;

    /// <summary>The side of the protected square, and its height. 72 dedicated protection boxes across 45
    /// corpus maps cluster at two, four and six blocks a side and three to five tall; six by five is the
    /// widest of the three and is <c>mame_i_shrunk_the_pvpers</c>'s exactly.</summary>
    public const int TypicalProtection = 6;

    /// <summary>How tall the protected box stands, centred on the drop.</summary>
    public const int ProtectHeight = 5;
}

/// <summary>
/// One rung of the mode ladder: what every opted-in objective becomes, and when.
///
/// <para>It is a whole-map statement rather than a per-objective one. A mode is a clock — both teams play the
/// same one, and a map whose red monument softened five minutes before blue's would be two matches.</para>
/// </summary>
/// <param name="After">When it fires, as a PGM duration (<c>15m</c>, <c>1h</c>). Required by PGM.</param>
/// <param name="Material">What every opted-in objective becomes: a block name, optionally <c>:data</c>.</param>
/// <param name="Name">What the boss bar and the announcement call it. Empty lets PGM name it off the
/// material, which is what most of the corpus does.</param>
[method: JsonConstructor]
public readonly record struct ModeIntent(string After, string Material, string Name = "");

/// <summary>
/// The ladder a destroy map takes when it states none of its own — the corpus's modal answer, measured over
/// the 314 DTM/DTC maps of <c>CommunityMaps</c> and <c>PublicMaps</c>: obsidian to
/// <see cref="ObjectiveDefaults.FirstMode"/>, then to <see cref="ObjectiveDefaults.SecondMode"/>.
/// </summary>
public static class ObjectiveModes
{
    /// <summary>Two rungs, which is what 100 of the 173 mode-carrying corpus maps have.</summary>
    public static IReadOnlyList<ModeIntent> Default { get; } =
    [
        new(ObjectiveDefaults.FirstModeAfter, ObjectiveDefaults.FirstMode),
        new(ObjectiveDefaults.SecondModeAfter, ObjectiveDefaults.SecondMode),
    ];

    /// <summary>The ladder a map actually gets: its own where it states one — an <b>empty</b> list included,
    /// which is an author saying they want none — and the default where it states nothing at all and has an
    /// objective for a mode to act on.</summary>
    public static IReadOnlyList<ModeIntent> For(MapIntent intent) =>
        intent.Modes ?? (HasDestroyGoal(intent) ? Default : []);

    /// <summary>Whether the map carries anything a mode could change. A wool is captured rather than broken,
    /// so a pure CTW map gets no ladder however long it runs.</summary>
    public static bool HasDestroyGoal(MapIntent intent) =>
        intent.Destroyables is { Count: > 0 } || intent.Cores is { Count: > 0 };
}

/// <summary>A world point (spawn location).</summary>
/// <param name="X">Its east–west position, in blocks.</param>
/// <param name="Y">Its height.</param>
/// <param name="Z">Its north–south position.</param>
public readonly record struct Pt(double X, double Y, double Z);

