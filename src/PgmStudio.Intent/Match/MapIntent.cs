using PgmStudio.Minecraft.Palette;
using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Intent;

/// <summary>What the author wants a new map to be, from which it is generated.</summary>
public sealed record MapIntent
{
    /// <summary>The teams to generate, or null to leave the map's own.</summary>
    public List<TeamDef>? Teams { get; init; }

    /// <summary>Where a player may start on a map without teams.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<StartIntent>? Starts { get; init; }

    /// <summary>Whether every player plays alone.</summary>
    [JsonIgnore] public bool IsFreeForAll => Starts is { Count: > 0 };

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

    /// <summary>The wools, one per defending team; empty leaves the map's own.</summary>
    public List<WoolIntent>? Wools { get; init; }

    /// <summary>The monument (DTM) goals; empty leaves the map's own.</summary>
    public List<DestroyableIntent>? Destroyables { get; init; }

    /// <summary>The core (DTC) goals; empty leaves the map's own.</summary>
    public List<CoreIntent>? Cores { get; init; }

    /// <summary>Control points: state centre or one side, symmetry copies; empty leaves the map's own.</summary>
    public List<ControlPointIntent>? ControlPoints { get; init; }

    /// <summary>The flags of King of the Flag and Capture the Flag; null leaves them.</summary>
    public List<FlagIntent>? Flags { get; init; }

    /// <summary>The score boxes: each pays a team for every player of theirs who walks into it, and sends that
    /// player home (<c>docs/pgm/score-boxes.md</c>). A box belongs to the team it scores for, so it fans by team
    /// as a spawn does. Null leaves the map's boxes untouched.</summary>
    public List<ScoreBoxIntent>? ScoreBoxes { get; init; }

    /// <summary>The zones the author states, or null to leave them.</summary>
    public List<ZoneIntent>? Zones { get; init; }

    /// <summary>The shops the map sells from, one catalogue for every team, each with the keeper set at every spawn.</summary>
    public List<ShopIntent>? Shops { get; init; }

    /// <summary>What the board <b>mints</b>: the generators that drop items on a clock for players to pick up
    /// (<c>docs/pgm/shops.md</c> §10). A spawn kit and the kill reward derived from it are the only other item
    /// sources a generated board has, so a shop priced in anything else — which is 764 of the corpus's 907
    /// icons — needs one of these. Null/empty is a board that mints nothing, which is every map with no
    /// economy. They do not fan: a board's mints differ in place, rate and tier, so each is stated.</summary>
    public List<SpawnerIntent>? Spawners { get; init; }

    /// <summary>The score that ends the match, null for the default of <see cref="MatchEnd"/> and zero for none.</summary>
    public int? ScoreLimit { get; init; }

    /// <summary>What a kill pays the killer's team, null or zero for nothing.</summary>
    public int? KillPoints { get; init; }

    /// <summary>How long the match runs, null for the map's own clock or the default of <see cref="MatchEnd"/>.</summary>
    public TimeLimitIntent? TimeLimit { get; init; }

    /// <summary>How the dead come back. Null leaves the map's own respawn untouched.</summary>
    public RespawnIntent? Respawn { get; init; }

    /// <summary>The lives each player has: a team with nobody left alive is out, so a board that states them is
    /// played to the last team standing as well as to its goals. Null leaves the map's blitz untouched; zero states
    /// none.</summary>
    public int? Lives { get; init; }

    /// <summary>Whether the kit's sword and bow kill at once; null leaves the map's rage untouched.</summary>
    public bool? Rage { get; init; }

    /// <summary>Whether a fall hurts a player; null leaves the map's fall damage untouched.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? FallDamage { get; init; }

    /// <summary>The height a player falls into the void below, dying with what they carry, whatever ground is
    /// under them. Null states none.</summary>
    public int? KillHeight { get; init; }

    /// <summary>When each goal changes material; null takes the default, empty none.</summary>
    public List<ModeIntent>? Modes { get; init; }

    /// <summary>What ends a long match on monuments or cores (<see cref="LongMatchEndings"/>), or null for the modes.</summary>
    [WordSet(typeof(LongMatchEndings)), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LongMatch { get; init; }

    /// <summary>The gamemodes this map is played as, derived from its goals by <see cref="Vocabulary.Gamemodes.From"/>.</summary>
    public IReadOnlyList<string> Gamemodes =>
    [
        .. Vocabulary.Gamemodes.From(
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
            scoresKillsOrDeaths: KillPoints > 0 && !IsFreeForAll,
            hasBlitz: Lives > 0,
            hasRage: Rage == true),
        .. (IsFreeForAll ? [Vocabulary.Gamemodes.Ffa] : Array.Empty<string>()),
        .. (Flags?.Any(flag => !flag.Owned) ?? false ? [Vocabulary.Gamemodes.Kotf] : Array.Empty<string>()),
        // PGM tags a box auxiliary and derives no gamemode from it, so a score box board states its own.
        .. (ScoreBoxes is { Count: > 0 } ? [Vocabulary.Gamemodes.Scorebox] : Array.Empty<string>()),
    ];

    /// <summary>The map's name and its authors; the gamemode and goal text follow from the intent's goals.</summary>
    public MetaIntent? Meta { get; init; }

    /// <summary>The confirmed symmetry of the map, which fans the authored orbit unit onto the other teams.</summary>
    public Fold? Symmetry { get; init; }

    /// <summary>Authoring aid (Teams step): island id → team id, colour-coding which team each island
    /// belongs to. Consumed by the <b>Spawn step</b> (not the generator): a spawn placed on a tagged island
    /// takes that island's team, and each orbit-filled spawn is (re)assigned by the island it lands on —
    /// making team inference + the orbit more accurate. Untagged islands stay neutral (e.g. a contested
    /// centre). Persisted with the intent.</summary>
    public Dictionary<string, string> IslandTeams { get; init; } = new();

    /// <summary>The redstone lines at wool room entrances.</summary>
    public List<RedstoneLine> RedstoneLines { get; init; } = new();

    /// <summary>The iron cubes standing on a piece that carries no room.</summary>
    public List<IronCube> IronCubes { get; init; } = new();

    /// <summary>The bedrock approach walls.</summary>
    public List<WallStructure> Walls { get; init; } = new();

    /// <summary>The defence chests.</summary>
    public List<ChestMarker> Chests { get; init; } = new();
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
public readonly record struct RedstoneLine(int X1, int Z1, int X2, int Z2, PieceId Stamp = default, string? Layer = null);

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
public readonly record struct IronCube(
    [property: JsonRequired] int MinX, [property: JsonRequired] int MinZ, [property: JsonRequired] bool Renew,
    PieceId Stamp = default, string Id = "", string? Layer = null)
{
    /// <summary>The cube centred on a marker, regrowing as a spawn's does.</summary>
    public static IronCube Around(double markerX, double markerZ)
    {
        var cube = RoomFrames.IronCube(markerX, markerZ);
        return new IronCube(cube.MinX, cube.MinZ, Renew: true);
    }
}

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
    int[][] Points, int TopY, PieceId Stamp = default, string Id = "",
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
    public IEnumerable<Column> Cells() => Line().Cells();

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

/// <summary>A chest of building blocks beside an approach wall (ST4).</summary>
/// <param name="X">The block it stands in, east to west.</param>
/// <param name="Z">That block, north to south.</param>
/// <param name="Turn">Which way its lid opens, in degrees clockwise with 0 north.</param>
/// <param name="Stamp">Which stamping of the structure this is.</param>
/// <param name="Id">The piece's id, which the piece route finds it by.</param>
/// <param name="Layer">The layer it stands on, <c>enclosure &lt;id&gt;</c> for a hall.</param>
/// <param name="Height">The course it stands on; null is the ground.</param>
[method: JsonConstructor]
public readonly record struct ChestMarker([property: JsonRequired] int X, [property: JsonRequired] int Z, int Turn = 0, PieceId Stamp = default, string Id = "", string? Layer = null,
    [property: JsonConverter(typeof(OptionalHeightJson)), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Height? Height = null)
{
    /// <summary>The side its lid opens toward.</summary>
    public Side Faces() => Side.North.Turned(Turns.Quarters(Turn / 90));

    /// <summary>The turn that opens a lid toward <paramref name="side"/>.</summary>
    public static int TurnOf(Side side) => Enumerable.Range(0, 4).First(quarters => Side.North.Turned(Turns.Quarters(quarters)) == side) * 90;
}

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

/// <summary>Reads an author stated as an object or, in an old document, as a name.</summary>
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

/// <summary>Where players may build over the void, how high, and what they may place.</summary>
public sealed record BuildIntent
{
    /// <summary>The highest course a block may be placed at; null takes the measured ceiling of a drawn map.</summary>
    public int? MaxHeight { get; init; }

    /// <summary>The buildable rectangles (over-void footprints/bridges), unioned by the generator.</summary>
    public List<PieceArea> Areas { get; init; } = new();

    /// <summary>No-build cutouts taken out of the area union, orbited with the areas on symmetric maps.</summary>
    public List<RegionRing> Holes { get; init; } = new();

    /// <summary>Whether still water lies at y 0 under every build area, instead of the outline round them.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Water { get; init; }

    /// <summary>What a player may do to blocks; null builds on wool, monument and core maps.</summary>
    [WordSet(typeof(BuildModes))]
    public string? Mode { get; init; }

    /// <summary>The materials an <see cref="BuildModes.Only"/> board lets players place and break, as PGM
    /// material names.</summary>
    public List<string> Materials { get; init; } = new();

    /// <summary>The mode this intent's board is played under: the stated one, or the default its goals
    /// imply.</summary>
    public string ModeFor(MapIntent intent) => Mode
        ?? (IsBuiltOn(intent) ? BuildModes.Void : BuildModes.Never);

    /// <summary>Whether the map is played for a wool, a destroyable or a core, which players reach by building.</summary>
    public static bool IsBuiltOn(MapIntent intent) =>
        intent.Wools is { Count: > 0 } || intent.Destroyables is { Count: > 0 } || intent.Cores is { Count: > 0 };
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
    [WordSet(typeof(TeamPalette), nameof(TeamPalette.Spellings), AnyCase = true)]
    public string Color { get; init; } = "";
}

/// <summary>One team's spawn: where its players enter, the region it owns and its house.</summary>
public sealed record SpawnIntent
{
    /// <summary>The piece's id, unique among the intent's play pieces (<see cref="PlayIds"/>).</summary>
    public string Id { get; init; } = "";

    /// <summary>Which layer's surface this stands on, or null for the top one. A stacked board has a surface
    /// per layer, and a thing stated for a hall lands on the deck roofing it unless it says which layer it
    /// meant.</summary>
    public string? Layer { get; init; }

    /// <summary>The authored unit this is an image of, and which image.</summary>
    public PieceId Stamp { get; init; }

    /// <summary>Whether a mirror image was taken of the authored unit, its left and right swapped (<see cref="Fold.Reflects"/>).</summary>
    public bool Reflected { get; init; }

    /// <summary>The team that enters here, by id.</summary>
    public string Team { get; init; } = "";

    /// <summary>Where it stands along x, west to east.</summary>
    [JsonRequired]
    public double X { get; init; }

    /// <summary>Where it stands along z, north to south.</summary>
    [JsonRequired]
    public double Z { get; init; }

    /// <summary>Its course on a map without a sketch; a wool room built on a sketch sets it instead.</summary>
    [JsonConverter(typeof(OptionalHeightJson))]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Height? Height { get; init; }

    /// <summary>Which way it looks, in degrees clockwise with 0 south.</summary>
    public double Turn { get; init; }

    /// <summary><see cref="X"/>, <see cref="Z"/> and a stated absolute course, else 0.</summary>
    [JsonIgnore] public Pt Point => new(X, (Height as Height.Absolute)?.Y ?? 0, Z);

    /// <summary>The region the spawn owns and its room stands on, as rings unioned; empty leaves it unprotected.</summary>
    public List<RegionRing> Protection { get; init; } = new();

    /// <summary>The doors the hall opens through, in the order they are cut.</summary>
    public List<StatedDoor> Doors { get; init; } = new();

    /// <summary>The house raised on the region, which the plan states and the author reshapes. Null leaves
    /// it to the default: one wing, the region inset by a block on every side and by up to the door gap in
    /// front of each door (WX1).</summary>
    public RoomHouse? House { get; init; }

    /// <summary>The house the room is raised as: <see cref="House"/> where it states a wing, else
    /// <see cref="RoomHouse.Default"/> opened wider on the side of each door it is cut with.</summary>
    public RoomHouse? Raised() => RoomHouse.Raised(House, Protection, [.. AskedDoors().Select(door => door.Edge).Distinct()], Point);

    /// <summary>The iron cubes asked for beside the spawn (WX8, WX9).</summary>
    public List<IronCube> Iron { get; init; } = new();

    /// <summary>The stated doors, else one centred on the wall the turn faces.</summary>
    public IReadOnlyList<AskedDoor> AskedDoors()
    {
        var stated = StatedDoor.Asked(Doors);
        if (stated.Count > 0) return stated;
        var facing = Heading.Direction(Heading.FullTurn(Turn), pitch: 0);
        return Sides.Nearest(((int)Math.Round(facing.X), (int)Math.Round(facing.Z)), Sides.All)
            is { } edge ? [new AskedDoor(edge)] : [];
    }
}

/// <summary>The observer/default spawn point.</summary>
public sealed record ObserverIntent
{
    /// <summary>Where it stands along x, west to east.</summary>
    [JsonRequired]
    public double X { get; init; }

    /// <summary>Where it stands along z, north to south.</summary>
    [JsonRequired]
    public double Z { get; init; }

    /// <summary>Its height, <c>over</c> the ground or <c>at</c> a course; none is on the ground.</summary>
    [JsonConverter(typeof(OptionalHeightJson))]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Height? Height { get; init; }

    /// <summary>Which way it looks, in degrees clockwise with 0 south.</summary>
    public double Turn { get; init; }

    /// <summary><see cref="X"/>, <see cref="Z"/> and a stated absolute course, else 0.</summary>
    [JsonIgnore] public Pt Point => new(X, (Height as Height.Absolute)?.Y ?? 0, Z);

    /// <summary>The sign holders beside the pad, which leave the default platform out; null lays both by default.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<SignHolder>? SignHolders { get; init; }
}

/// <summary>Two blocks of bedrock with two signs, the map's name and its authors.</summary>
public sealed record SignHolder
{
    /// <summary>The middle of the edge between blocks and signs along x.</summary>
    [JsonRequired]
    public double X { get; init; }

    /// <summary>Where it stands along z, north to south.</summary>
    [JsonRequired]
    public double Z { get; init; }

    /// <summary>Its course, <c>at</c> or <c>over</c> the usual one; none is one above the pad's floor.</summary>
    [JsonConverter(typeof(OptionalHeightJson))]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Height? Height { get; init; }

    /// <summary>Which way its signs face, in degrees clockwise with 0 north.</summary>
    public int Turn { get; init; } = 180;

    /// <summary><see cref="X"/>, <see cref="Z"/> and a stated absolute course, else 0.</summary>
    [JsonIgnore] public Pt Point => new(X, (Height as Height.Absolute)?.Y ?? 0, Z);
}

/// <summary>Where a wool is dispensed.</summary>
public sealed record WoolSpawnIntent
{
    /// <summary>East-west position.</summary>
    [JsonRequired]
    public double X { get; init; }

    /// <summary>North-south position.</summary>
    [JsonRequired]
    public double Z { get; init; }

    /// <summary>The course it stands at; none stands it on the ground.</summary>
    [JsonConverter(typeof(OptionalHeightJson))]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Height? Height { get; init; }

    /// <summary>The position as a point, at the stated course or zero.</summary>
    [JsonIgnore]
    public Pt Point => new(X, (Height as Height.Absolute)?.Y ?? 0, Z);

    /// <summary>A spawn at this point, standing at its course.</summary>
    public static WoolSpawnIntent At(Pt at) => new() { X = at.X, Z = at.Z, Height = new Height.Absolute(Column.BlockHolding(at.X, at.Y, at.Z).Y) };

    /// <summary>The same spawn moved to the column of <paramref name="at"/>.</summary>
    public WoolSpawnIntent Moved(Pt at) => this with { X = at.X, Z = at.Z };
}

/// <summary>One goal wool: its owner, room, spawn and monuments.</summary>
public sealed record WoolIntent
{
    /// <summary>The piece's id, unique among the intent's play pieces (<see cref="PlayIds"/>).</summary>
    public string Id { get; init; } = "";

    /// <summary>The stamps switched off for it (<see cref="StampSwitches"/>); null runs every one.</summary>
    [WordSet(typeof(StampSwitches))]
    public string[]? StampsOff { get; init; }

    /// <summary>Its sky marker's height, <c>over</c> the ground or <c>at</c> a course; null hangs it over the build ceiling.</summary>
    [JsonConverter(typeof(OptionalHeightJson))]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Height? MarkerHeight { get; init; }

    /// <summary>Which layer's surface this stands on, or null for the top one. A stacked board has a surface
    /// per layer, and a thing stated for a hall lands on the deck roofing it unless it says which layer it
    /// meant.</summary>
    public string? Layer { get; init; }

    /// <summary>The authored unit this is an image of, and which image.</summary>
    public PieceId Stamp { get; init; }

    /// <summary>Whether a mirror image was taken of the authored unit, its left and right swapped (<see cref="Fold.Reflects"/>).</summary>
    public bool Reflected { get; init; }

    /// <summary>The team that defends this wool, by id.</summary>
    public string Owner { get; init; } = "";
    /// <summary>Dye colour as a slug such as <c>light_blue</c>, the owner team's colour where empty.</summary>
    [WordSet(typeof(WoolColors), nameof(WoolColors.Spellings), AnyCase = true)]
    public string Color { get; init; } = "";
    /// <summary>The region the wool room owns and stands on, as rings unioned; empty until it is drawn.</summary>
    public List<RegionRing> Protection { get; init; } = new();
    /// <summary>Where the wool is dispensed, floored to whole blocks for the goal's <c>location</c>.</summary>
    [JsonRequired]
    public WoolSpawnIntent Spawn { get; init; } = new();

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

    /// <summary><see cref="House"/> where it states a wing, else the default room.</summary>
    public RoomHouse? Raised() => RoomHouse.Raised(House, Protection, [], Spawn.Point);

    /// <summary>The doors the room opens through, already fanned; empty takes one, on the side meeting the most ground.</summary>
    public List<StatedDoor> Doors { get; init; } = new();
}

/// <summary>
/// A door a room states: the wall it is cut in and the point it is centred on, in blocks.
/// </summary>
/// <param name="Edge">Where its wall faces: <c>north</c>, <c>south</c>, <c>west</c> or <c>east</c>.</param>
/// <param name="X">The point's x; without one it stands mid-wall.</param>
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

    /// <summary>The paint of its stated style; absent, plain oak.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? Paint { get; init; }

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
    public static RoomHouse Over(Rectangle room) => new() { Wings = [Wing(room)] };

    /// <summary>The one-wing walled house a room stating none is raised as, or null for a region of no ring.</summary>
    public static RoomHouse? Default(IReadOnlyCollection<RegionRing> region, IReadOnlyList<Side> doorEdges, Pt marker)
    {
        if (region.Bounds() is not { } ground) return null;
        var footprint = RoomFrames.DefaultFootprint(RegionSpan.Blocks(ground), doorEdges, marker.X, marker.Z, walled: true);
        return Over(footprint);
    }

    /// <summary><paramref name="stated"/> where it holds a wing, else <see cref="Default"/> wearing the style it
    /// states.</summary>
    public static RoomHouse? Raised(RoomHouse? stated, IReadOnlyCollection<RegionRing> region, IReadOnlyList<Side> doorEdges, Pt marker) =>
        stated is { Wings.Count: > 0 } ? stated
        : Default(region, doorEdges, marker) is { } raised
            ? raised with { Style = stated?.Style ?? default, Paint = stated?.Paint, Chests = stated?.Chests, Monuments = stated?.Monuments }
            : null;

    /// <summary>The cells the first wing covers, max-exclusive — the room; null for a house with no wing.</summary>
    [JsonIgnore]
    public Rectangle? Room => Wings.Count == 0 ? null : RectOf(Wings[0]);

    /// <summary>The rectangle round every wing, max-exclusive; null for a house with no wing.</summary>
    [JsonIgnore]
    public Rectangle? Bounds => Wings.Count == 0 ? null : Rectangle.Around(Wings.Select(RectOf));

    /// <summary>The cells each wing covers, max-exclusive, the room first.</summary>
    public IEnumerable<Rectangle> Rects() => Wings.Select(RectOf);

    /// <summary>The same house carried by <paramref name="map"/>, which turns it by <paramref name="turn"/>.</summary>
    public RoomHouse Mapped(Func<Rectangle, Rectangle> map, Turn turn = Turn.None)
    {
        var moved = this with
        {
            Wings = [.. Wings.Select(wing => Wing(map(RectOf(wing))) with { Spec = wing.Spec with { Ridge = wing.Spec.Ridge?.Turned(turn) } })],
        };
        if (Room is not { } room || moved.Room is not { } image) return moved;
        var (from, onto) = (new Frame(Column.Holding(room.MinX, room.MinZ)), new Frame(Column.Holding(image.MinX, image.MinZ)));
        List<int[]>? Carried(List<int[]>? cells) => cells is null ? null : [.. cells.Select(cell =>
        {
            if (cell.Length != 2) return cell;
            var (middleX, middleZ) = map(from.ToMap(ColumnRect.FromSize(cell[0], cell[1], 1, 1))).Centre;
            var (dx, dz) = onto.ToLocal(Column.Holding(middleX, middleZ));
            return new[] { dx, dz };
        })];
        return moved with { Chests = Carried(Chests), Monuments = Carried(Monuments) };
    }

    /// <summary>The cells a wing covers, max-exclusive; its corners are floored and inclusive.</summary>
    public static Rectangle RectOf(AuthoredWing wing)
    {
        return ColumnRect.Around(wing.Corners.Take(2).Select(corner => Column.Holding(corner[0], corner[1])));
    }

    private static AuthoredWing Wing(Rectangle cells)
    {
        var last = cells.Shifted(-1, -1);
        return new([[cells.MinX, cells.MinZ], [last.MaxX, last.MaxZ]]);
    }
}

/// <summary>A wool monument: the team that captures this wool, and where they place it.</summary>
public sealed record MonumentIntent
{
    /// <summary>Which layer's surface this stands on, or null for the top one. A stacked board has a surface
    /// per layer, and a thing stated for a hall lands on the deck roofing it unless it says which layer it
    /// meant.</summary>
    public string? Layer { get; init; }

    /// <summary>The team that captures the wool here, by id.</summary>
    public string Team { get; init; } = "";

    /// <summary>East-west block the wool is placed on; without x and z it sits in the spawn house.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? X { get; init; }

    /// <summary>North-south block the wool is placed on.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Z { get; init; }

    /// <summary>The course it stands at, else the ground; unused where a sketch builds the wool room.</summary>
    [JsonConverter(typeof(OptionalHeightJson))]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Height? Height { get; init; }

    /// <summary>Whether a column is stated, in the spawn or out of it.</summary>
    [JsonIgnore]
    public bool Placed => X is not null && Z is not null;

    /// <summary>The stated block, at the stated course or zero; default where none is stated.</summary>
    [JsonIgnore]
    public Pt Location
    {
        get => Placed ? new Pt(X!.Value, (Height as Height.Absolute)?.Y ?? 0, Z!.Value) : default;
        init => (X, Z, Height) = value == default
            ? ((double?)null, (double?)null, (Height?)null)
            : (value.X, value.Z, new Height.Absolute(Column.BlockHolding(value.X, value.Y, value.Z).Y));
    }
}

/// <summary>One monument (DTM) goal, defended by <see cref="Owner"/> and broken by every other team.</summary>
public sealed record DestroyableIntent
{
    /// <summary>The piece's id, unique among the intent's play pieces (<see cref="PlayIds"/>).</summary>
    public string Id { get; init; } = "";

    /// <summary>The stamps switched off for it (<see cref="StampSwitches"/>); null runs every one.</summary>
    [WordSet(typeof(StampSwitches))]
    public string[]? StampsOff { get; init; }

    /// <summary>Its sky marker's height, <c>over</c> the ground or <c>at</c> a course; null hangs it over the build ceiling.</summary>
    [JsonConverter(typeof(OptionalHeightJson))]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Height? MarkerHeight { get; init; }

    /// <summary>Which layer's surface this stands on, or null for the top one. A stacked board has a surface
    /// per layer, and a thing stated for a hall lands on the deck roofing it unless it says which layer it
    /// meant.</summary>
    public string? Layer { get; init; }

    /// <summary>The authored unit this is an image of, and which image.</summary>
    public PieceId Stamp { get; init; }

    /// <summary>The DEFENDING team — the same meaning as <see cref="WoolIntent.Owner"/>.</summary>
    public string Owner { get; init; } = "";
    /// <summary>Required by PGM; the compiler names it from owner and index.</summary>
    public string Name { get; init; } = "";

    /// <summary>What the goal is called in a sentence about it (<see cref="PlayIds.GoalName"/>).</summary>
    [JsonIgnore] public string GoalName => PlayIds.GoalName(Id, Name, Owner);

    /// <summary>The recipe of blocks it is built of, by name: the map's own, else the studio's.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public string? Recipe { get; init; }

    private readonly GoalRecipe? _shape;

    /// <summary>The blocks of <see cref="Recipe"/> as they stand about its column, or null where no recipe holds them.</summary>
    [JsonIgnore]
    public GoalRecipe? Shape
    {
        get => _shape ?? (GoalLibrary.Find(Recipe) is { } parts ? new GoalRecipe(parts) : null);
        init => _shape = value;
    }

    /// <summary>The blocks' extent about the goal's column; its stated <see cref="Box"/>'s, else one block, without a recipe.</summary>
    [JsonIgnore]
    public BlockSize Extent => Shape?.Bounds.Size ?? Box?.Size ?? new BlockSize(1, 1, 1);

    /// <summary>The columns the goal takes where its recipe stands on the column of <see cref="Anchor"/>.</summary>
    [JsonIgnore]
    public ColumnRect Footprint => Shape?.FootprintAt(ObjectiveFootprint.AnchorCell(Anchor))
        ?? ObjectiveFootprint.Anchored(Anchor, (Extent.Width, Extent.Depth));

    /// <summary>A PGM material match naming blocks of the recipe; null counts the commonest block.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Materials { get; init; }

    /// <summary>The material the goal counts.</summary>
    [JsonIgnore] public string Counted => Materials is { Length: > 0 } stated ? stated : Shape?.Majority ?? ObjectiveDefaults.Materials;

    /// <summary>The blocks of the recipe a player breaks for the goal; 0 where the material names no block.</summary>
    [JsonIgnore] public int CountedBlocks => Shape is { } shape && Blocks.MatchesFully(Counted) ? shape.Count(Blocks.Matching(Counted)) : 0;

    /// <summary>Whether the defending team may put a broken block back. Off by the studio's own ruling
    /// (<see cref="ObjectiveDefaults.Repairable"/>): obsidian the attacker drops is obsidian the defender
    /// picks up, and a monument rebuilt as fast as it is broken is not a goal.</summary>
    public bool Repairable { get; init; } = ObjectiveDefaults.Repairable;

    /// <summary>Whether the monument is a seal: a barricade in the way to a wool room that players break part of
    /// to get past. The walk over the built board passes a seal's blocks and stops at every other monument's,
    /// so absent is closed.</summary>
    public bool Seal { get; init; }

    /// <summary>East-west column of the marker the structure is centred on.</summary>
    [JsonRequired]
    public double X { get; init; }

    /// <summary>North-south column of that marker.</summary>
    [JsonRequired]
    public double Z { get; init; }

    /// <summary>The marker column as a point.</summary>
    [JsonIgnore]
    public Pt Anchor { get => new(X, 0, Z); init => (X, Z) = (value.X, value.Z); }

    /// <summary>How high it stands: <c>over</c> the ground under it, or <c>at</c> a course with no plate or chest.</summary>
    [JsonConverter(typeof(GoalHeightJson))]
    public Height Height { get; init; } = new Height.Area(ObjectiveDefaults.DestroyableOver);

    /// <summary>The volume its blocks stand in, stated by a map that ships its own world.</summary>
    public BlockCuboid? Box { get; init; }
}

/// <summary>
/// One core (DTC) goal: an obsidian casing of lava, defended by <see cref="Owner"/>.
/// </summary>
public sealed record CoreIntent
{
    /// <summary>The piece's id, unique among the intent's play pieces (<see cref="PlayIds"/>).</summary>
    public string Id { get; init; } = "";

    /// <summary>The stamps switched off for it (<see cref="StampSwitches"/>); null runs every one.</summary>
    [WordSet(typeof(StampSwitches))]
    public string[]? StampsOff { get; init; }

    /// <summary>Its sky marker's height, <c>over</c> the ground or <c>at</c> a course; null hangs it over the build ceiling.</summary>
    [JsonConverter(typeof(OptionalHeightJson))]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Height? MarkerHeight { get; init; }

    /// <summary>Which layer's surface this stands on, or null for the top one. A stacked board has a surface
    /// per layer, and a thing stated for a hall lands on the deck roofing it unless it says which layer it
    /// meant.</summary>
    public string? Layer { get; init; }

    /// <summary>The authored unit this is an image of, and which image.</summary>
    public PieceId Stamp { get; init; }

    /// <summary>The DEFENDING team. Emitted as the XML's <c>team</c> attribute, not <c>owner</c> — a PGM
    /// inconsistency we mirror in the XML while naming the field for what it means.</summary>
    public string Owner { get; init; } = "";
    /// <summary>Optional: PGM names a core per team itself.</summary>
    public string Name { get; init; } = "";

    /// <summary>What the goal is called in a sentence about it (<see cref="PlayIds.GoalName"/>).</summary>
    [JsonIgnore] public string GoalName => PlayIds.GoalName(Id, Name, Owner);

    /// <summary>East-west column of the marker the casing is centred on.</summary>
    [JsonRequired]
    public double X { get; init; }

    /// <summary>North-south column of that marker.</summary>
    [JsonRequired]
    public double Z { get; init; }

    /// <summary>The marker column as a point.</summary>
    [JsonIgnore]
    public Pt Anchor { get => new(X, 0, Z); init => (X, Z) = (value.X, value.Z); }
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
    [JsonIgnore] public int CasingHeight => ObjectiveDefaults.CoreCasing(Lava, LavaHeight, OpenTop).Height;

    /// <summary>How thick its wall is. Fixed rather than authored — the lava footprint is measured inside
    /// it, so a second thickness knob would only be a way of contradicting the first number.</summary>
    [JsonIgnore] public int Shell => ObjectiveDefaults.CoreShell;
    /// <summary>How high the casing stands: <c>over</c> the ground under it, or <c>at</c> a course.</summary>
    [JsonConverter(typeof(GoalHeightJson))]
    public Height Height { get; init; } = new Height.Area(ObjectiveDefaults.CoreOver);

    /// <summary>Blocks the lava must fall below the casing to leak.</summary>
    public int Leak { get; init; } = ObjectiveDefaults.CoreLeak;

    /// <summary>The volume its casing and lava stand in, stated by a map that ships its own world.</summary>
    public BlockCuboid? Box { get; init; }

    /// <summary>Blocks to dig under the core; none for a core <c>at</c> a course.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? DigDepth => Height.OverGround is { } over ? ObjectiveDefaults.DigDepth(Leak, over) : null;
}

/// <summary>One control point: a pad of ground a team owns by standing on it, fanned by its position.</summary>
public sealed record ControlPointIntent
{
    /// <summary>The piece's id, which the piece route finds it by.</summary>
    public string Id { get; init; } = "";

    /// <summary>The stamps switched off for it (<see cref="StampSwitches"/>); null runs every one.</summary>
    [WordSet(typeof(StampSwitches))]
    public string[]? StampsOff { get; init; }

    /// <summary>Its sky marker's height, <c>over</c> the ground or <c>at</c> a course; null hangs it over the build ceiling.</summary>
    [JsonConverter(typeof(OptionalHeightJson))]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Height? MarkerHeight { get; init; }

    /// <summary>Which layer's surface this stands on, or null for the top one. A stacked board has a surface
    /// per layer, and a thing stated for a hall lands on the deck roofing it unless it says which layer it
    /// meant.</summary>
    public string? Layer { get; init; }

    /// <summary>The authored unit this is an image of, and which image.</summary>
    public PieceId Stamp { get; init; }

    /// <summary>What the sidebar calls it. Empty lets PGM name it: "Hill", "Hill 2", "Hill 3", off one
    /// counter running across the document — which is a better default than anything invented here, so an
    /// unnamed point is left unnamed rather than given a name the author never chose.</summary>
    public string Name { get; init; } = "";

    /// <summary>East-west column of the marker the pad is centred on.</summary>
    [JsonRequired]
    public double X { get; init; }

    /// <summary>North-south column of that marker.</summary>
    [JsonRequired]
    public double Z { get; init; }

    /// <summary>The marker column as a point.</summary>
    [JsonIgnore]
    public Pt Anchor { get => new(X, 0, Z); init => (X, Z) = (value.X, value.Z); }

    /// <summary>The pad's side, or a disc's diameter, in blocks, and bounded by
    /// <see cref="ObjectiveDefaults.MinControlPointSize"/>/<see cref="ObjectiveDefaults.MaxControlPointSize"/>.</summary>
    public int Size { get; init; } = ObjectiveDefaults.ControlPointSize;

    /// <summary>The side of the pad that is laid: <see cref="Size"/> held to its bounds.</summary>
    [JsonIgnore]
    public int PadSize => Math.Clamp(Size, ObjectiveDefaults.MinControlPointSize, ObjectiveDefaults.MaxControlPointSize);

    /// <summary>What the pad is laid as (<see cref="ControlPointShapes"/>): a square of <see cref="Size"/> a side,
    /// or a disc of that diameter, captured inside a cylinder over it.</summary>
    [WordSet(typeof(ControlPointShapes))]
    public string Shape { get; init; } = ControlPointShapes.Square;

    /// <summary>What holding it pays its owner, per second.</summary>
    public double Points { get; init; } = ObjectiveDefaults.ControlPointPoints;

    /// <summary>How long a team holds it alone to take it, as a PGM duration; unused by a touch point.</summary>
    [RegularExpression(PgmWordings.Duration)]
    public string CaptureTime { get; init; } = ObjectiveDefaults.ControlPointCaptureTime;

    /// <summary>How it is taken (<see cref="CaptureModes"/>): held alone for the capture time, or touched.</summary>
    [WordSet(typeof(CaptureModes))]
    public string CaptureMode { get; init; } = CaptureModes.Hold;
}

/// <summary>How long a match runs, and what decides it when the clock runs out (<c>docs/pgm/match.md</c>).</summary>
public sealed record TimeLimitIntent
{
    /// <summary>The match length as a PGM duration such as <c>8m30s</c>, empty for no limit.</summary>
    [RegularExpression(PgmWordings.Duration)]
    public string Duration { get; init; } = "";

    /// <summary>What decides the match when the time runs out (<see cref="TimeResults"/>).</summary>
    [WordSet(typeof(TimeResults))]
    public string Result { get; init; } = TimeResults.Default;
}

/// <summary>How the dead come back (<c>docs/pgm/match.md</c>).</summary>
public sealed record RespawnIntent
{
    /// <summary>The least wait after death, as PGM writes a duration; empty for PGM's two seconds.</summary>
    [RegularExpression(PgmWordings.Duration)]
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
    [WordSet(typeof(WoolColors), nameof(WoolColors.Spellings), AnyCase = true)]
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

    /// <summary>How long a dropped flag lies before it goes home, as a PGM duration, null for the default.</summary>
    [RegularExpression(PgmWordings.Duration)]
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

    /// <summary>The flag's name, else its team's; empty for nobody's unnamed flag.</summary>
    public string Called(IEnumerable<TeamDef>? teams) =>
        Name.Length > 0 ? Name
        : !Owned ? ""
        : teams?.FirstOrDefault(team => IntentNaming.TeamId(team.Id) == IntentNaming.TeamId(Team)) is { Name.Length: > 0 } owner
            ? $"{owner.Name} Flag"
            : $"{TeamPalette.Label(Team)} Flag";

    /// <summary>The banner's dye: the flag's own, else its team's colour as a dye, else white.</summary>
    public string BannerColor(IEnumerable<TeamDef>? teams) =>
        Color is { Length: > 0 } color ? color
        : Owned && teams?.FirstOrDefault(team => IntentNaming.TeamId(team.Id) == IntentNaming.TeamId(Team)) is { } owner
            ? WoolColors.Nearest(owner.Color).Replace('_', ' ')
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

    /// <summary>The rings it covers, unioned.</summary>
    public List<RegionRing> Area { get; init; } = new();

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
    /// <summary>The authored unit this is an image of, and which image.</summary>
    public PieceId Stamp { get; init; }

    /// <summary>The team the box scores for.</summary>
    public string Team { get; init; } = "";

    /// <summary>The blocks the box covers, inclusive.</summary>
    public BlockCuboid Box { get; init; }

    /// <summary>The side the box opens to (<see cref="EdgeWords"/>), or null for the side toward its team's spawn.</summary>
    [WordSet(typeof(EdgeWords))]
    public string? Door { get; init; }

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

    /// <summary>The authored unit this is an image of, and which image.</summary>
    public PieceId Stamp { get; init; }

    /// <summary>What the sidebar calls the post.</summary>
    public string Name { get; init; } = "";

    /// <summary>Where it stands along x, west to east.</summary>
    [JsonRequired]
    public double X { get; init; }

    /// <summary>Where it stands along z, north to south.</summary>
    [JsonRequired]
    public double Z { get; init; }

    /// <summary>Its course where the map has no sketch, which else the ground sets.</summary>
    [JsonConverter(typeof(OptionalHeightJson))]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Height? Height { get; init; }

    /// <summary>Which way the banner faces, in degrees clockwise with 0 south; null as it stands.</summary>
    public double? Turn { get; init; }

    /// <summary><see cref="X"/>, <see cref="Z"/> and a stated absolute course, else 0.</summary>
    [JsonIgnore] public Pt At => new(X, (Height as Height.Absolute)?.Y ?? 0, Z);
}

/// <summary>One shop the board sells from: a menu of at least one category, and the keeper that opens it.</summary>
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

    /// <summary>The keeper that opens it, or null for a shop without one.</summary>
    public ShopkeeperIntent? Keeper { get; init; }

    /// <summary>Whether a menu is written: it has an id and a tab that sells something.</summary>
    [JsonIgnore]
    public bool IsWritten => Id.Trim().Length > 0 && Categories.Any(category => category.IsWritten);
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

    /// <summary>Whether it is written: it has an id, a stack to draw and at least one thing to buy.</summary>
    [JsonIgnore]
    public bool IsWritten => Id.Trim().Length > 0 && Material.Trim().Length > 0 && Items.Any(item => item.Material.Trim().Length > 0);
}

/// <summary>One price in one currency, and the colour the menu draws it in.</summary>
/// <param name="Price">How many of <paramref name="Currency"/> a purchase costs. Zero is free.</param>
/// <param name="Currency">The material paid in. Empty is only legal at a zero price.</param>
/// <param name="Color">The chat colour the price is drawn in, as a colour <b>name</b>. Empty takes PGM's
/// gold, which is what 581 of the corpus's 907 icons leave it at.</param>
[method: JsonConstructor]
public readonly record struct ShopPaymentIntent(int Price, string Currency,
    [property: WordSet(typeof(ChatColorWords), nameof(ChatColorWords.Spellings), AnyCase = true)] string Color = "");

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

/// <summary>The keeper that opens a shop: its name, its kind and where it stands, one per team spawn where it states no place.</summary>
public sealed record ShopkeeperIntent
{
    /// <summary>The label floating over it. Empty lets PGM label it with the shop's id.</summary>
    public string Name { get; init; } = "";

    /// <summary>The Bukkit entity type to spawn; empty takes PGM's villager.</summary>
    public string Mob { get; init; } = "";

    /// <summary>The column it stands in along x, or null for one keeper at every team spawn.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? X { get; init; }

    /// <summary>The column it stands in along z, stated with <see cref="X"/>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Z { get; init; }

    /// <summary>Where its feet stand: <c>over</c> the ground, or <c>at</c> a course; null stands them on the ground.</summary>
    [JsonConverter(typeof(OptionalHeightJson))]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Height? Height { get; init; }

    /// <summary>A region of the document it stands in, in place of <see cref="X"/> and <see cref="Z"/>.</summary>
    public string Region { get; init; } = "";

    /// <summary>Which way it looks, in degrees clockwise with 0 south.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Turn { get; init; }

    /// <summary>Whether the keeper names its own place.</summary>
    [JsonIgnore] public bool Stands => X is not null || Region.Trim().Length > 0;
}

/// <summary>A point a player may start at on a map without teams.</summary>
public sealed record StartIntent
{
    /// <summary>Where it stands along x, west to east.</summary>
    [JsonRequired]
    public double X { get; init; }

    /// <summary>Where it stands along z, north to south.</summary>
    [JsonRequired]
    public double Z { get; init; }

    /// <summary>Its height, <c>over</c> the ground or <c>at</c> a course; none is on the ground.</summary>
    [JsonConverter(typeof(OptionalHeightJson))]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Height? Height { get; init; }

    /// <summary>Which way it looks, in degrees clockwise with 0 south.</summary>
    public double Turn { get; init; }

    /// <summary><see cref="X"/>, <see cref="Z"/> and a stated absolute course, else 0.</summary>
    [JsonIgnore] public Pt Point => new(X, (Height as Height.Absolute)?.Y ?? 0, Z);
}

/// <summary>One stack a <see cref="SpawnerIntent"/> drops, every time it fires.</summary>
/// <param name="Material">The block or item name, optionally <c>:data</c>. Required.</param>
/// <param name="Amount">How many of it lands per drop.</param>
[method: JsonConstructor]
public readonly record struct SpawnerDrop([property: RegularExpression(PgmWordings.Material)] string Material, int Amount = 1);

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
    /// <summary>The name its regions are minted from, unique among the spawners.</summary>
    public string Id { get; init; } = "";

    /// <summary>Where the stack lands along x: a half is the middle of a block, a whole number a corner.</summary>
    public required double X { get; init; }

    /// <summary>Where the stack lands along z.</summary>
    public required double Z { get; init; }

    /// <summary>The course the stack lands on; null lays the pad as the top block of the ground.</summary>
    [JsonConverter(typeof(OptionalHeightJson))]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Height? Height { get; init; }

    /// <summary>How near a player stands, in blocks, for the clock to run.</summary>
    public double Reach { get; init; } = TypicalReach;

    /// <summary>The side of the square round the drop nobody may build in or dig; 0 writes none.</summary>
    public int Protect { get; init; } = TypicalProtection;

    /// <summary>How long between drops, as a PGM duration (<c>30s</c>, <c>1m</c>).</summary>
    [RegularExpression(PgmWordings.Duration)]
    public string Delay { get; init; } = MedianDelay;

    /// <summary>How many drops may lie uncollected; null takes PGM's default.</summary>
    public int? MaxEntities { get; init; } = TypicalMaxEntities;

    /// <summary>What it drops each time; a spawner with none is left out.</summary>
    public List<SpawnerDrop> Drops { get; init; } = new();

    /// <summary>The block laid under the drop, as <c>name</c> or <c>name:data</c>; empty lays none.</summary>
    public string Pad { get; init; } = "";

    /// <summary>The median delay of the corpus spawners that drop a shop currency.</summary>
    public const string MedianDelay = "10s";

    /// <summary>The most common cap of those spawners.</summary>
    public const int TypicalMaxEntities = 5;

    /// <summary>The most common radius of a corpus player region.</summary>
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

/// <summary>One mode change: what every opted-in goal becomes, and when.</summary>
/// <param name="After">When it fires, as a PGM duration (<c>15m</c>, <c>1h</c>).</param>
/// <param name="Material">What every opted-in goal becomes: a block name, optionally <c>:data</c>.</param>
/// <param name="Name">The name on the boss bar and announcement; empty for PGM's own.</param>
[method: JsonConstructor]
public readonly record struct ModeIntent([property: RegularExpression(PgmWordings.Duration)] string After,
    [property: RegularExpression(PgmWordings.Material)] string Material, string Name = "");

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

    /// <summary>The stated mode changes, even an empty list; the default when unstated.</summary>
    public static IReadOnlyList<ModeIntent> For(MapIntent intent) =>
        intent.Modes ?? (HasDestroyGoal(intent) && intent.LongMatch != LongMatchEndings.EfficiencyVariables ? Default : []);

    /// <summary>Whether the map carries anything a mode could change. A wool is captured rather than broken,
    /// so a pure CTW map gets no ladder however long it runs.</summary>
    public static bool HasDestroyGoal(MapIntent intent) =>
        intent.Destroyables is { Count: > 0 } || intent.Cores is { Count: > 0 };
}

/// <summary>The height of a goal, a marker or the observer stand: <c>over</c> the ground or <c>at</c> a course, never over each column's ground.</summary>
public class GoalHeightJson : JsonConverter<Height>
{
    private static readonly HeightJson Stored = new();

    /// <inheritdoc/>
    public override bool HandleNull => true;

    /// <inheritdoc/>
    public override Height Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        Stored.Read(ref reader, typeToConvert, options) is var height and not Height.Local
            ? height
            : throw new JsonException($"a height here states '{HeightJson.Over}' or '{HeightJson.At}'");

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, Height value, JsonSerializerOptions options) => Stored.Write(writer, value, options);
}

/// <summary>A <see cref="GoalHeightJson"/> that may be left out or null.</summary>
public sealed class OptionalHeightJson : GoalHeightJson
{
    /// <inheritdoc/>
    public override bool HandleNull => false;
}

/// <summary>A world point (spawn location).</summary>
/// <param name="X">Its position along x, in blocks.</param>
/// <param name="Y">Its height.</param>
/// <param name="Z">Its position along z.</param>
public readonly record struct Pt(double X, double Y, double Z)
{
    public static implicit operator Vec3(Pt at) => new(at.X, at.Y, at.Z);
    public static implicit operator Pt(Vec3 at) => new(at.X, at.Y, at.Z);
}

