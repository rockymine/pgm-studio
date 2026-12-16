using PgmStudio.World;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Sketch;

/// <summary>One entry of an <see cref="Enclosure"/> as the build derives it: the floor cells it opens from, the
/// step out of the enclosure, and the passage through the surround.</summary>
/// <param name="Shape">The id of the shape that states the entry.</param>
/// <param name="Edge">The edge of that shape's outline it opens on.</param>
/// <param name="Face">The floor cells along the edge the entry opens from, across its width.</param>
/// <param name="Out">The step from a face cell out of the enclosure.</param>
/// <param name="Passage">The cells of the way through the surround, each with the top of its floor.</param>
/// <param name="LipFloorY">The y the lip over the passage hangs down to, from the roof's floor.</param>
/// <param name="Rise">How many blocks the entry's flight bridges going out, under 0 where it descends; 0 where
/// the entry has no flight.</param>
/// <param name="Flight">The treads of the flight, each cell with its top, from the first cell past the face,
/// which lies level with the floor: a tread is <see cref="Enclosure.TreadLength"/> long and one block from the
/// last, and the last tread's first cell is the flight's outer end.</param>
/// <param name="Place">The flat entry plate past the flight's outer end, each cell with its top, the last tread's.</param>
/// <param name="Cheeks">The cheek walls beside the treads past the surround, each cell with its top.</param>
/// <param name="Lip">The cells the lip hangs over: the passage, and the void beside it in the passage's rows from
/// wall to wall.</param>
public sealed record EnclosureEntry(
    string Shape, int Edge, IReadOnlyList<(int X, int Z)> Face, (int X, int Z) Out,
    IReadOnlyDictionary<(int X, int Z), int> Passage, int LipFloorY, int Rise,
    IReadOnlyDictionary<(int X, int Z), int> Flight, IReadOnlyDictionary<(int X, int Z), int> Place,
    IReadOnlyDictionary<(int X, int Z), int> Cheeks, IReadOnlySet<(int X, int Z)> Lip)
{
    /// <summary>The treads at the flight's outer end: those with no tread past them.</summary>
    public IEnumerable<(int X, int Z)> Head => Flight.Keys.Where(cell => !Flight.ContainsKey((cell.X + Out.X, cell.Z + Out.Z)));
}

/// <summary>
/// An underground section as the build derives it from the shapes stating <c>operation: enclose</c>: the floor
/// they draw, and outward from it the void, the surround and the roof. Shapes of one layer whose floors touch
/// are one enclosure, under one flat roof.
///
/// <para>The surround is a band stack measured out from the floor's outline by square distance: the void
/// <see cref="VoidWidth"/> wide, the fill <see cref="FillWidth"/> and the bedrock <see cref="BedrockWidth"/>.
/// The shapes state what the floor cannot: void added, void held back, openings and the bedrock cores between
/// them; the fill and the bedrock are grown round the floor and every void. No void lies past the edge an entry
/// opens on unless it is added, so the fill and the bedrock end <see cref="FillWidth"/> +
/// <see cref="BedrockWidth"/> past the entry's face and the passage runs through them, lined on both sides as
/// the floor is.</para>
///
/// <para>Every y is the world's. A top is exclusive: a floor whose top is 11 has its highest block at
/// y 10.</para>
/// </summary>
/// <param name="Id">The id of the first of its shapes, in document order.</param>
/// <param name="Layer">The layer its shapes are drawn on; the roof and the ground over it are that layer's.</param>
/// <param name="Shapes">The ids of its shapes, in document order.</param>
/// <param name="FloorY">The y its floor, its fill and its bedrock stand from where no ground gives one.</param>
/// <param name="RoofY">The y of the roof's slab: the highest top of the floor under it and the clearance over
/// it.</param>
/// <param name="Cover">The least depth of ground over the roof's slab.</param>
/// <param name="Floor">The floor's cells, each with its top.</param>
/// <param name="Void">The cells of the void: round the floor, added, and the openings. Air from the bottom to the
/// roof, and to the sky where <see cref="Open"/>.</param>
/// <param name="Open">The cells of the void past an entry's surround, under no roof.</param>
/// <param name="Fill">The cells of the fill round floor and void: solid from the bottom to the roof.</param>
/// <param name="Bedrock">The cells of the bedrock ring round the fill, and of the stated cores.</param>
/// <param name="Entries">The entries through the surround.</param>
/// <param name="Through">The last of <see cref="Parts"/> the build lays; null lays every part.</param>
/// <param name="LowerRoofs">The floor cells under a roof lower than <see cref="RoofY"/>, each with the y of its
/// slab.</param>
public sealed record Enclosure(
    string Id, string Layer, IReadOnlyList<string> Shapes, int FloorY, int RoofY, int Cover,
    IReadOnlyDictionary<(int X, int Z), int> Floor,
    IReadOnlySet<(int X, int Z)> Void, IReadOnlySet<(int X, int Z)> Open,
    IReadOnlySet<(int X, int Z)> Fill, IReadOnlySet<(int X, int Z)> Bedrock,
    IReadOnlyList<EnclosureEntry> Entries, string? Through = null,
    IReadOnlyDictionary<(int X, int Z), int>? LowerRoofs = null)
{
    /// <summary>How wide the void beside the floor is.</summary>
    public const int VoidWidth = 3;
    /// <summary>How wide the fill round floor and void is.</summary>
    public const int FillWidth = 2;
    /// <summary>How wide the bedrock ring round the fill is.</summary>
    public const int BedrockWidth = 1;
    /// <summary>The least clearance of the enclosure's roof over the highest top of the floor under it, and the
    /// one a shape stating none takes. A shape stating less stands under a lower roof of its own.</summary>
    public const int LeastClearance = 13;
    /// <summary>The least clearance of a lower roof over its shape's floor.</summary>
    public const int LeastLowerClearance = 3;
    /// <summary>The clearance a wool room on a hall's floor stands under where the build does not say how tall its
    /// shell is: the shipped wool shell's top course over its floor, so the slab lies on the shell.</summary>
    public const int ShellClearance = 8;
    /// <summary>The cover a shape stating none takes, and the most one may state.</summary>
    public const int CoverDepth = 2;
    /// <summary>The height of a lip where an entry states none, and the most one may state.</summary>
    public const int LipHeight = 3;
    /// <summary>The least height of a lip.</summary>
    public const int LeastLip = 2;

    /// <summary>The most blocks a flight bridges.</summary>
    public const int MostRise = 7;
    /// <summary>How long a tread of a flight is, along the flight.</summary>
    public const int TreadLength = 2;
    /// <summary>How long the flat entry plate past a flight's outer end is at least, along the flight: room for the teams
    /// to arrive and fight. An entry stating a longer <c>place</c> has a longer one.</summary>
    public const int LeastPlaceLength = 10;
    /// <summary>How wide a cheek wall is, across the flight it stands beside.</summary>
    public const int CheekWidth = 3;
    /// <summary>A cheek wall falling a block a row, from the top of the roof's cover beside the surround or from the
    /// last tread's top plus the flight's length, whichever stands higher, down to the last tread's height;
    /// past the flight's outer end it stands beside the flat entry plate. The form an entry stating none has.</summary>
    public const string AngledCheeks = "angled";
    /// <summary>A cheek wall level with the top of the roof's cover, or <c>cheek_height</c> over the last tread, for
    /// the flight's length, ending flush with its outer end.</summary>
    public const string LevelCheeks = "level";
    /// <summary>No cheek wall: the ground the flight is cut into is its side.</summary>
    public const string NoCheeks = "none";
    /// <summary>The cheek forms an entry may state.</summary>
    public static readonly string[] CheekForms = [AngledCheeks, LevelCheeks, NoCheeks];

    /// <summary>The treads and the cheek walls past the surround, laid at their tops before any standing shape.</summary>
    public const string TreadsPart = "treads";
    /// <summary>The flat entry plates, laid at their tops before any standing shape.</summary>
    public const string PlatesPart = "plates";
    /// <summary>The floor: the lane solid to its top, with the air over it to the roof.</summary>
    public const string FloorPart = "floor";
    /// <summary>The void beside the floor.</summary>
    public const string VoidPart = "void";
    /// <summary>The surround: the fill and the bedrock ring.</summary>
    public const string SurroundPart = "surround";
    /// <summary>The roof's slab with its cover, the passages and the lip over each.</summary>
    public const string RoofPart = "roof";

    /// <summary>The flights: each entry's treads cut open to the sky past the roof, and the flat entry plate past
    /// each flight's outer end.</summary>
    public const string FlightsPart = "flights";
    /// <summary>The cheek walls beside each flight that climbs out.</summary>
    public const string CheeksPart = "cheeks";

    /// <summary>The parts an enclosure is laid in, in order, each a stage of the ground.</summary>
    public static readonly string[] Parts = [TreadsPart, PlatesPart, FloorPart, VoidPart, SurroundPart, RoofPart, FlightsPart, CheeksPart];

    /// <summary>The parts laid among the first steps, before any standing shape; the rest are laid after the ground's fixes.</summary>
    public static readonly string[] FirstParts = [TreadsPart, PlatesPart];

    /// <summary>The structure this enclosure is: a thing the build derives from its touching floors and the document
    /// never states, with its id.</summary>
    public BoardThing Thing => new(Id, ThingKinds.Structure, Layers);

    /// <summary>The layer its <see cref="Thing"/>'s floor, fill and bedrock ring are written under, below the layer
    /// its shapes are drawn on, with the treads and cheek walls past the surround. A play piece standing in the hall
    /// names it as its layer, and its surface is the hall's floor.</summary>
    public string PartsLayer => PartsLayerOf(Id);

    /// <summary>The layer its <see cref="Thing"/>'s columns over a lower roof are written under, from the lower slab
    /// to the hall's roof: the face the hall sees, kept off <see cref="PartsLayer"/> so the floor under it stays
    /// that layer's surface.</summary>
    public string LowerRoofLayer => $"{PartsLayer} lower roofs";

    /// <summary>The layers its <see cref="Thing"/> is written under.</summary>
    public IReadOnlyList<string> Layers => [PartsLayer, LowerRoofLayer];

    /// <summary>Every cell its <see cref="Thing"/> writes, with the layer it is written under: the floor, the fill,
    /// the bedrock ring, the passages, the treads and the cheek walls under <see cref="PartsLayer"/>, and the lower
    /// roofs' columns under <see cref="LowerRoofLayer"/>.</summary>
    public IEnumerable<(string Layer, (int X, int Z) Cell)> ThingCells =>
        Floor.Keys.Concat(Fill).Concat(Bedrock)
            .Concat(Entries.SelectMany(entry => entry.Passage.Keys.Concat(entry.Flight.Keys).Concat(entry.Cheeks.Keys)))
            .Select(cell => (PartsLayer, cell))
            .Concat((LowerRoofs?.Keys ?? []).Select(cell => (LowerRoofLayer, cell)));

    /// <summary>The layer an enclosure whose id is <paramref name="id"/> writes its parts under.</summary>
    public static string PartsLayerOf(string id) => $"enclosure {id}";

    /// <summary>The name of the stage <paramref name="part"/> is laid as.</summary>
    public string StageOf(string part) => StageNames.Of(StageNames.Enclose, $"{Id} {part}");

    /// <summary>The parts this enclosure is laid in: <see cref="Parts"/> up to <see cref="Through"/>, each where an
    /// entry has its cells.</summary>
    public IReadOnlyList<string> Laid =>
        [.. (Through is { } last && Array.IndexOf(Parts, last) is >= 0 and var at ? Parts[..(at + 1)] : Parts)
            .Where(part => part switch
            {
                TreadsPart => Entries.Any(entry => entry.Flight.Keys.Any(cell => !entry.Passage.ContainsKey(cell)) || entry.Cheeks.Count > 0),
                PlatesPart => Entries.Any(entry => entry.Place.Count > 0),
                FlightsPart => Entries.Any(entry => entry.Flight.Count > 0),
                CheeksPart => Entries.Any(entry => entry.Cheeks.Count > 0),
                _ => true,
            })];

    /// <summary>The y of the roof's slab over <paramref name="cell"/>: its lower roof's where it has one.</summary>
    public int RoofYAt((int X, int Z) cell) => LowerRoofs?.GetValueOrDefault(cell, RoofY) ?? RoofY;

    /// <summary>Every cell under the roof: the floor, the void that is not open, the fill, the bedrock and the
    /// passages.</summary>
    public IEnumerable<(int X, int Z)> Roofed =>
        Floor.Keys.Concat(Void.Where(cell => !Open.Contains(cell))).Concat(Fill).Concat(Bedrock)
            .Concat(Entries.SelectMany(entry => entry.Passage.Keys)).Distinct();

    /// <summary>The hall: the floor and the void beside it, the cells whose air the surround and the roof close.</summary>
    public IEnumerable<(int X, int Z)> Hall => Floor.Keys.Concat(Void);

    /// <summary>The runs of this enclosure that are bedrock, each from its floor y to its top y, the top
    /// exclusive: the bedrock ring from the floor of its run in <paramref name="columns"/> to the roof's floor,
    /// and the roof's slab, one block thick over every cell under the roof. A part that is not laid has none.</summary>
    public IEnumerable<ColumnSegment> BedrockRuns(IEnumerable<ColumnSegment> columns)
    {
        if (Laid.Contains(SurroundPart))
            foreach (var run in columns.Where(run => run.Layer == PartsLayer && run.YTop == RoofY && Bedrock.Contains(run.Cell)))
                yield return run;
        if (Laid.Contains(RoofPart))
            foreach (var cell in Roofed)
                yield return new ColumnSegment(cell.X, cell.Z, RoofYAt(cell), RoofYAt(cell) + 1, Layer);
    }

    /// <summary>Whether a shape states an enclosure the build reads.</summary>
    public static bool Is(SketchShape shape) => shape.Operation == ShapeOperations.Enclose && Unread(shape) is null;

    /// <summary>Why a shape stating <c>operation: enclose</c> is not read as one, or null where it is or it
    /// states another operation. A shape that is not read is laid as an <c>add</c>.</summary>
    public static string? Unread(SketchShape shape)
    {
        if (shape.Operation != ShapeOperations.Enclose) return null;
        if (shape.Type is not (ShapeKinds.Polygon or ShapeKinds.Lasso) || shape.Vertices is not { Length: >= 3 })
            return $"states `operation: enclose` and is a {(shape.Type is { Length: > 0 } kind ? kind : "shape")}, not a polygon";
        if (shape.Controls is { Count: > 0 })
            return "states `operation: enclose` with curved edges (`controls`), and an enclosure's outline is straight";
        if (shape.Role is not null || shape.Override || shape.HeightMode is not null || shape.Frames is not null
            || shape.Sides is not null || shape.Points is not null)
            return "states `operation: enclose` beside `override`, `role`, `height_mode`, `frames`, `sides` or `points`";
        if (shape.Clearance is { } clearance && clearance < LeastLowerClearance)
            return $"states a `clearance` of {clearance}, and a roof stands {LeastLowerClearance} or more over the floor";
        if (shape.Cover is { } cover && cover is < 1 or > CoverDepth)
            return $"states a `cover` of {cover}, and a roof's cover is 1 to {CoverDepth} deep";
        if (shape.Through is { } through && !Parts.Contains(through))
            return $"states `through: {through}`, which is not one of {string.Join(", ", Parts)}";
        foreach (var (field, outlines) in Statements(shape))
            for (var at = 0; at < outlines.Length; at++)
                if (Unoutlined(outlines[at]) is { } why) return $"states `{field}` ({at + 1}) {why}";
        var cells = Shape.Inside(SketchRasterizer.ShapeOf(shape).Outline).ToHashSet();
        var entries = shape.Entries ?? [];
        for (var at = 0; at < entries.Count; at++)
            if (Opening(shape, entries[at], cells).Why is { } why) return $"states an entry ({at + 1}) {why}";
        return null;
    }

    /// <summary>The outlines a shape states beside its floor, each list under its field's name.</summary>
    private static IEnumerable<(string Field, double[][][] Outlines)> Statements(SketchShape shape) =>
        new (string, double[][][]?)[]
        {
            ("added_void", shape.AddedVoid), ("no_void", shape.NoVoid), ("openings", shape.Openings), ("cores", shape.Cores),
        }.Where(stated => stated.Item2 is not null).Select(stated => (stated.Item1, stated.Item2!));

    /// <summary>Why <paramref name="outline"/> is not a ring of <c>[x, z]</c> points covering a block, or null where
    /// it is.</summary>
    private static string? Unoutlined(double[][]? outline)
    {
        if (outline is null || outline.Length < 3) return "with fewer than 3 points";
        if (outline.Any(point => point is not { Length: 2 } || !double.IsFinite(point[0]) || !double.IsFinite(point[1])))
            return "with a point that is not [x, z]";
        if (!Shape.Inside(outline).Any()) return "that covers no block";
        return null;
    }

    /// <summary>The cells the outlines of <paramref name="shapes"/> under one field cover.</summary>
    private static HashSet<(int X, int Z)> Outlined(IEnumerable<SketchShape> shapes, Func<SketchShape, double[][][]?> field) =>
        [.. shapes.SelectMany(shape => field(shape) ?? []).SelectMany(outline => Shape.Inside(outline))];

    /// <summary>Where an entry opens: the floor cells along its edge across its width and the step out, or why
    /// it cannot be read. <paramref name="cells"/> are the cells of the shape's own outline.</summary>
    private static (List<(int X, int Z)> Face, (int X, int Z) Out, (int First, int Last) Along, string? Why)
        Opening(SketchShape shape, SketchEntry? entry, IReadOnlySet<(int X, int Z)> cells)
    {
        (List<(int X, int Z)>, (int X, int Z), (int, int), string?) Not(string why) => ([], (0, 0), (0, 0), why);
        var ring = shape.Vertices!;
        if (entry is null) return Not("that is not an object");
        if (entry.Edge < 0 || entry.Edge >= ring.Length)
            return Not($"on edge {entry.Edge}, and the outline has edges 0 to {ring.Length - 1}");
        if (entry.Lip is { } lip && lip is < LeastLip or > LipHeight)
            return Not($"with a `lip` of {lip}, and a lip is {LeastLip} to {LipHeight} high");
        if (entry.Rise is { } rise && (rise == 0 || Math.Abs(rise) > MostRise))
            return Not($"with a `rise` of {rise}, and a flight bridges 1 to {MostRise} blocks up or down");
        if (entry.Place is { } place && entry.Rise is null)
            return Not($"with a `place` of {place} and no `rise`, and only a flight has a flat entry plate");
        if (entry.Place is { } length && length < LeastPlaceLength)
            return Not($"with a `place` of {length}, and a flat entry plate is at least {LeastPlaceLength} long");
        if (entry.Cheeks is { } form && !CheekForms.Contains(form))
            return Not($"with `cheeks: {form}`, which is not one of {string.Join(", ", CheekForms)}");
        if (entry.Cheeks is { } stated && entry.Rise is not > 1)
            return Not($"with `cheeks: {stated}` and no flight climbing more than a block, and only such a flight has cheeks");
        if (entry.CheekHeight is { } height && entry.Cheeks != LevelCheeks)
            return Not($"with a `cheek_height` of {height} and no `cheeks: {LevelCheeks}`, and only a level cheek has a height");
        if (entry.CheekHeight is < 1)
            return Not($"with a `cheek_height` of {entry.CheekHeight}, and a cheek stands at least a block over the last tread");
        var (from, to) = (ring[entry.Edge], ring[(entry.Edge + 1) % ring.Length]);
        var alongX = Math.Abs(from[1] - to[1]) < 1e-9;
        if (!alongX && Math.Abs(from[0] - to[0]) >= 1e-9)
            return Not($"on edge {entry.Edge}, which runs along neither x nor z");

        // Along the edge the cells are those whose centres lie between its ends; across it, the two rows
        // either side of its line, of which the one holding the shape's floor is the face.
        var (low, high) = alongX ? (Math.Min(from[0], to[0]), Math.Max(from[0], to[0])) : (Math.Min(from[1], to[1]), Math.Max(from[1], to[1]));
        var (first, last) = ((int)Math.Ceiling(low - 0.5), (int)Math.Ceiling(high - 0.5) - 1);
        var line = alongX ? from[1] : from[0];
        var before = (int)Math.Ceiling(line - 0.5) - 1;
        (int X, int Z) At(int along, int across) => alongX ? (along, across) : (across, along);
        var span = Enumerable.Range(first, Math.Max(0, last - first + 1)).ToList();
        var (inBefore, inAfter) = (span.Count(along => cells.Contains(At(along, before))), span.Count(along => cells.Contains(At(along, before + 1))));
        if (inBefore == inAfter) return Not($"on edge {entry.Edge}, which has no floor on one side of it alone");
        if (entry.Width < 1 || entry.Width > span.Count)
            return Not($"with a `width` of {entry.Width}, and edge {entry.Edge} is {span.Count} blocks long");
        var inside = inBefore > inAfter ? before : before + 1;
        var step = inBefore > inAfter ? 1 : -1;
        var start = first + (span.Count - entry.Width) / 2;
        var face = Enumerable.Range(start, entry.Width).Select(along => At(along, inside)).ToList();
        if (face.Any(cell => !cells.Contains(cell))) return Not($"on edge {entry.Edge}, whose floor does not reach it across the entry's width");
        return (face, alongX ? (0, step) : (step, 0), (first, last), null);
    }

    /// <summary>The enclosures the shapes of one layer state, in document order of their first shape.
    /// <paramref name="shapes"/> are the layer's shapes that state an enclosure the build reads
    /// (<see cref="Is"/>), each with the cells of its floor and their tops in the layer's own y, and
    /// <paramref name="baseY"/> the layer's. <paramref name="rooms"/> are the wool rooms standing on a hall's floor,
    /// each with the cells of its region and the clearance its shell takes: a room whose region meets an enclosure's
    /// floor is a part of it, floored level with the floor it meets, under a roof of its own over its shell, and with
    /// no void within the void's width of it.</summary>
    internal static List<Enclosure> Of(string layer, int baseY,
                                      IReadOnlyList<(SketchShape Shape, IReadOnlyDictionary<(int X, int Z), int> Tops)> shapes,
                                      IReadOnlyList<(IReadOnlyCollection<(int X, int Z)> Cells, int Clearance)>? rooms = null)
    {
        var placed = new HashSet<int>();
        // Shapes whose floors share a cell or an edge of one are one enclosure.
        var group = Enumerable.Range(0, shapes.Count).ToArray();
        int Root(int at) { while (group[at] != at) at = group[at] = group[group[at]]; return at; }
        var owner = new Dictionary<(int X, int Z), int>();
        for (var at = 0; at < shapes.Count; at++)
            foreach (var cell in shapes[at].Tops.Keys)
                foreach (var beside in Beside4.Prepend((0, 0)))
                    if (owner.TryGetValue((cell.X + beside.Item1, cell.Z + beside.Item2), out var other))
                        group[Root(at)] = Root(other);
                    else if (beside == (0, 0)) owner[cell] = at;

        var enclosures = new List<Enclosure>();
        foreach (var members in Enumerable.Range(0, shapes.Count).GroupBy(Root).OrderBy(members => members.Min()))
        {
            var own = members.OrderBy(at => at).Select(at => shapes[at]).ToList();
            var floor = new Dictionary<(int X, int Z), int>();
            foreach (var (_, tops) in own)
                foreach (var (cell, top) in tops) floor[cell] = top + baseY;

            var hall = floor.Keys.ToHashSet();
            var joined = new List<(HashSet<(int X, int Z)> Cells, int Clearance)>();
            for (var at = 0; at < (rooms?.Count ?? 0); at++)
            {
                var room = rooms![at];
                var meets = room.Cells.SelectMany(cell => Beside4.Prepend((0, 0)).Select(beside => (cell.X + beside.Item1, cell.Z + beside.Item2)))
                    .Where(hall.Contains).ToList();
                if (meets.Count == 0 || !placed.Add(at)) continue;
                var level = meets.Max(cell => floor[cell]);
                foreach (var cell in room.Cells) floor.TryAdd(cell, level);
                joined.Add((room.Cells.ToHashSet(), room.Clearance));
            }

            // No void lies past the line of an edge an entry opens on, along that edge and the void's width
            // to either end of it, nor where a shape holds it back; an added void and an opening are void all
            // the same.
            var entries = new List<(SketchShape Shape, SketchEntry Entry, List<(int X, int Z)> Face, (int X, int Z) Out)>();
            var kept = new HashSet<(int X, int Z)>();
            foreach (var (shape, tops) in own)
                foreach (var entry in shape.Entries ?? [])
                {
                    // A hole the layer cuts across an entry's face leaves it opening on no floor, and it is not laid.
                    var (face, step, along, why) = Opening(shape, entry, tops.Keys.ToHashSet());
                    if (why is not null) continue;
                    entries.Add((shape, entry, face, step));
                    for (var past = 1; past <= VoidWidth; past++)
                        for (var at = along.First - VoidWidth; at <= along.Last + VoidWidth; at++)
                            kept.Add(step.X == 0 ? (at, face[0].Z + past * step.Z) : (face[0].X + past * step.X, at));
                }
            var stating = own.Select(member => member.Shape).ToList();
            var openings = stating.SelectMany(shape => shape.Openings ?? [])
                .Select(outline => Shape.Inside(outline).Where(cell => !floor.ContainsKey(cell)).ToHashSet())
                .Where(cells => cells.Count > 0).ToList();
            var hollow = Grown(floor.Keys, VoidWidth).Where(cell => !floor.ContainsKey(cell) && !kept.Contains(cell)).ToHashSet();
            foreach (var (cells, _) in joined) hollow.ExceptWith(Grown(cells, VoidWidth));
            hollow.ExceptWith(Outlined(stating, shape => shape.NoVoid));
            hollow.UnionWith(Outlined(stating, shape => shape.AddedVoid).Concat(openings.SelectMany(cells => cells))
                .Where(cell => !floor.ContainsKey(cell)));

            // A passage runs from the entry's face through the surround's width. The fill and the bedrock are
            // measured round it as round the floor, so its sides are lined, and they end at its outer end.
            // Shapes stating no clearance, or one of 13 or more, share the enclosure's roof; a shape stating less
            // stands under a lower roof of its own, over its own floor.
            static bool Lower(SketchShape shape) => shape.Clearance is < LeastClearance;
            var shared = own.Where(member => !Lower(member.Shape)).ToList();
            int OwnTop((SketchShape Shape, IReadOnlyDictionary<(int X, int Z), int> Tops) member) => member.Tops.Values.Max() + baseY;
            var roofY = shared.Count > 0
                ? shared.Max(OwnTop) + shared.Max(member => member.Shape.Clearance ?? LeastClearance)
                : own.Max(member => OwnTop(member) + member.Shape.Clearance!.Value);
            var lowerRoofs = new Dictionary<(int X, int Z), int>();
            var shapeRoof = new Dictionary<string, int>();
            foreach (var member in own)
            {
                var roof = Lower(member.Shape) ? Math.Min(roofY, OwnTop(member) + member.Shape.Clearance!.Value) : roofY;
                shapeRoof[member.Shape.Id] = roof;
                if (roof < roofY)
                    foreach (var cell in member.Tops.Keys) lowerRoofs[cell] = roof;
            }
            foreach (var (cells, clearance) in joined)
            {
                var roof = Math.Min(roofY, cells.Max(cell => floor[cell]) + clearance);
                if (roof < roofY)
                    foreach (var cell in cells) lowerRoofs[cell] = roof;
            }
            var wall = FillWidth + BedrockWidth;
            var derived = new List<EnclosureEntry>();
            var beyond = new HashSet<(int X, int Z)>();
            var open = new HashSet<(int X, int Z)>();
            foreach (var (shape, entry, face, step) in entries)
            {
                (int X, int Z) At(int along, int past) => step.X == 0 ? (along, face[0].Z + past * step.Z) : (face[0].X + past * step.X, along);
                int Along((int X, int Z) cell) => step.X == 0 ? cell.X : cell.Z;
                int Past((int X, int Z) cell) => step.X == 0 ? (cell.Z - face[0].Z) * step.Z : (cell.X - face[0].X) * step.X;

                var passage = new Dictionary<(int X, int Z), int>();
                foreach (var from in face)
                    for (var past = 1; past <= wall; past++)
                    {
                        var cell = (from.X + past * step.X, from.Z + past * step.Z);
                        if (floor.ContainsKey(cell) || hollow.Contains(cell)) break;
                        passage[cell] = floor[from];
                    }
                var (first, last) = (face.Min(Along), face.Max(Along));

                // The lip spans the passage's rows from wall to wall: the passage and the void either side of it.
                // The surround ends past it, and the void past its rows is open to the sky.
                var lip = new HashSet<(int X, int Z)>(passage.Keys);
                for (var past = 1; past <= wall; past++)
                {
                    for (var at = first; at <= last; at++)
                        if (hollow.Contains(At(at, past))) lip.Add(At(at, past));
                    for (var at = first - 1; hollow.Contains(At(at, past)); at--) lip.Add(At(at, past));
                    for (var at = last + 1; hollow.Contains(At(at, past)); at++) lip.Add(At(at, past));
                }
                var (low, high) = (lip.Concat(face).Min(Along) - wall, lip.Concat(face).Max(Along) + wall);
                for (var past = wall + 1; past <= 2 * wall; past++)
                    for (var at = low; at <= high; at++) beyond.Add(At(at, past));
                open.UnionWith(hollow.Where(cell => Past(cell) > wall && Along(cell) >= low && Along(cell) <= high));

                // The flight's treads run out from the face, each a block from the last; the flat entry plate lies
                // past the last at its height; a cheek wall stands either side of the treads past the surround,
                // on the far side of any void beside them, in the form the entry states.
                var rise = entry.Rise ?? 0;
                var length = TreadLength * Math.Abs(rise);
                var (flight, place, cheeks) = (new Dictionary<(int X, int Z), int>(), new Dictionary<(int X, int Z), int>(), new Dictionary<(int X, int Z), int>());
                foreach (var from in face)
                    for (var past = 1; rise != 0 && past <= Math.Max(length, wall) + (entry.Place ?? LeastPlaceLength); past++)
                    {
                        var cell = (from.X + past * step.X, from.Z + past * step.Z);
                        var tread = Math.Min(Math.Abs(rise), past / TreadLength);
                        if (past > Math.Max(length, wall)) place[cell] = floor[from] + rise;
                        else flight[cell] = floor[from] + Math.Sign(rise) * tread;
                    }
                var form = entry.Cheeks ?? AngledCheeks;
                if (rise > 0 && length > wall && form != NoCheeks)
                {
                    var over = shapeRoof[shape.Id] + 1 + own.Max(member => member.Shape.Cover ?? CoverDepth);
                    foreach (var (edge, from, side) in new[] { (face[0], first, -1), (face[^1], last, 1) })
                    {
                        var head = floor[edge] + rise - 1;
                        var anchor = Math.Max(over + wall, head + length);
                        for (var past = wall + 1; form == LevelCheeks ? past <= length : anchor - past >= head; past++)
                        {
                            var course = form == LevelCheeks ? (entry.CheekHeight is { } height ? head + height : over - 1) : anchor - past;
                            var across = 1;
                            while (hollow.Contains(At(from + side * across, past))) across++;
                            for (var width = 0; width < CheekWidth; width++) cheeks[At(from + side * (across + width), past)] = course + 1;
                        }
                    }
                }
                derived.Add(new EnclosureEntry(shape.Id, entry.Edge, face, step, passage, shapeRoof[shape.Id] - (entry.Lip ?? LipHeight),
                                               rise, flight, place, cheeks, lip));
            }

            var passages = derived.SelectMany(entry => entry.Passage.Keys).ToList();
            var inside = floor.Keys.Concat(hollow.Where(cell => !open.Contains(cell))).Concat(passages).ToHashSet();
            var lined = Grown(inside, FillWidth);
            var cut = beyond.Concat(hollow).Concat(Unlined(inside, openings, wall)).ToHashSet();
            var fill = lined.Where(cell => !inside.Contains(cell) && !cut.Contains(cell)).ToHashSet();
            var bedrock = Grown(inside, wall).Where(cell => !lined.Contains(cell) && !cut.Contains(cell)).ToHashSet();
            var cores = Outlined(stating, shape => shape.Cores).Where(cell => !inside.Contains(cell) && !hollow.Contains(cell)).ToList();
            bedrock.UnionWith(cores);
            fill.ExceptWith(cores);

            // A tread, a flat entry plate or a cheek wall lies outside the surround: under the roof only the passage
            // carries treads.
            var roofed = inside.Concat(fill).Concat(bedrock).ToHashSet();
            Dictionary<(int X, int Z), int> Outside(IReadOnlyDictionary<(int X, int Z), int> cells, IReadOnlyDictionary<(int X, int Z), int> keep) =>
                cells.Where(cell => keep.ContainsKey(cell.Key) || !roofed.Contains(cell.Key)).ToDictionary(cell => cell.Key, cell => cell.Value);
            var none = new Dictionary<(int X, int Z), int>();
            derived = [.. derived.Select(entry => entry with
            {
                Flight = Outside(entry.Flight, entry.Passage), Place = Outside(entry.Place, none), Cheeks = Outside(entry.Cheeks, none),
            })];

            enclosures.Add(new Enclosure(
                own[0].Shape.Id, layer, [.. own.Select(member => member.Shape.Id)],
                baseY + (int)Math.Round(own.Min(member => Math.Max(0, member.Shape.Floor ?? 0))), roofY,
                own.Max(member => member.Shape.Cover ?? CoverDepth), floor, hollow, open, fill, bedrock, derived,
                own.Select(member => member.Shape.Through).FirstOrDefault(through => through is not null), lowerRoofs));
        }
        return enclosures;
    }

    /// <summary>This enclosure with every cell carried by <paramref name="carry"/>: an image of it under one of
    /// the board's axes, holding the drawn enclosure's own cells.</summary>
    internal Enclosure Image(Func<(int X, int Z), (int X, int Z)> carry)
    {
        HashSet<(int X, int Z)> Carried(IEnumerable<(int X, int Z)> cells) => [.. cells.Select(carry)];
        Dictionary<(int X, int Z), int> Topped(IReadOnlyDictionary<(int X, int Z), int> tops) =>
            tops.ToDictionary(top => carry(top.Key), top => top.Value);
        return this with
        {
            Floor = Topped(Floor), LowerRoofs = LowerRoofs is null ? null : Topped(LowerRoofs), Void = Carried(Void), Open = Carried(Open), Fill = Carried(Fill), Bedrock = Carried(Bedrock),
            Entries = [.. Entries.Select(entry =>
            {
                var from = entry.Face[0];
                var (at, beyond) = (carry(from), carry((from.X + entry.Out.X, from.Z + entry.Out.Z)));
                return entry with
                {
                    Face = [.. entry.Face.Select(carry)], Out = (beyond.X - at.X, beyond.Z - at.Z),
                    Passage = Topped(entry.Passage), Flight = Topped(entry.Flight), Place = Topped(entry.Place),
                    Cheeks = Topped(entry.Cheeks), Lip = Carried(entry.Lip),
                };
            })],
        };
    }

    /// <summary>Lays the parts past <see cref="FirstParts"/> of <paramref name="enclosures"/> into <paramref name="segments"/>, answering one stage per part laid.</summary>
    internal static List<BuildStep> Lay(List<ColumnSegment> segments, IReadOnlyList<IReadOnlyList<Enclosure>> enclosures)
    {
        var stages = new List<BuildStep>();
        foreach (var copies in enclosures)
        {
            var drawn = copies[0];
            var later = drawn.Laid.Except(FirstParts).ToList();
            if (later.Count == 0) continue;
            var touched = copies.SelectMany(copy => copy.Touched).ToHashSet();
            var above = new Dictionary<(int X, int Z), (int Floor, int Top)>();
            foreach (var run in segments.Where(run => run.Layer == drawn.Layer && touched.Contains(run.Cell)))
                above[run.Cell] = above.TryGetValue(run.Cell, out var held)
                    ? (Math.Min(held.Floor, run.YFloor), Math.Max(held.Top, run.YTop))
                    : (run.YFloor, run.YTop);
            segments.RemoveAll(run => run.Layer == drawn.Layer && touched.Contains(run.Cell));
            var bottoms = above.ToDictionary(run => run.Key, run => run.Value.Floor);
            var under = new Dictionary<(int X, int Z), (int Floor, int Top)>();
            var faces = new Dictionary<(int X, int Z), (int Floor, int Top)>();

            foreach (var part in later)
            {
                var courses = new Dictionary<(int X, int Z), (int Floor, int TopCourse)>();
                foreach (var copy in copies)
                    foreach (var (cell, runs) in copy.Columns(part, above, under, bottoms))
                    {
                        var changed = Changed([above.GetValueOrDefault(cell), under.GetValueOrDefault(cell), faces.GetValueOrDefault(cell)],
                                              [runs.Above, runs.Under, runs.Face]);
                        Put(above, cell, runs.Above);
                        Put(under, cell, runs.Under);
                        Put(faces, cell, runs.Face);
                        if (changed is not { } span) continue;
                        courses[cell] = courses.TryGetValue(cell, out var known)
                            ? (Math.Min(known.Floor, span.Floor), Math.Max(known.TopCourse, span.TopCourse))
                            : span;
                    }
                stages.Add(new BuildStep(drawn.StageOf(part), BuildStepKinds.Enclosure, courses)
                           { Hold = GroundHold.Structure, Thing = drawn.Id, Part = part });
            }

            foreach (var (cell, run) in above) segments.Add(new ColumnSegment(cell.X, cell.Z, run.Floor, run.Top, drawn.Layer));
            foreach (var (cell, run) in under) segments.Add(new ColumnSegment(cell.X, cell.Z, run.Floor, run.Top, drawn.PartsLayer));
            foreach (var (cell, run) in faces) segments.Add(new ColumnSegment(cell.X, cell.Z, run.Floor, run.Top, drawn.LowerRoofLayer));
        }
        return stages;

        static void Put(Dictionary<(int X, int Z), (int Floor, int Top)> runs, (int X, int Z) cell, (int Floor, int Top)? run)
        {
            if (run is { } stands && stands.Top > stands.Floor) runs[cell] = stands;
            else runs.Remove(cell);
        }
    }

    /// <summary>Every cell a part of this enclosure writes.</summary>
    internal IEnumerable<(int X, int Z)> Touched =>
        Roofed.Concat(Void).Concat(Entries.SelectMany(entry => entry.Flight.Keys.Concat(entry.Place.Keys).Concat(entry.Cheeks.Keys)));

    /// <summary>The columns <paramref name="part"/> lays: per cell, the run of the enclosure's layer over the
    /// roof's floor, the run of its <see cref="Thing"/> under it, and the run of the thing over a lower roof's slab
    /// up to the hall's roof, the face the hall sees, each null where none stands. <paramref name="above"/> and
    /// <paramref name="under"/> are the first two as they stand, and <paramref name="bottoms"/> the y each column's
    /// ground stood from before any part was laid.</summary>
    private IEnumerable<((int X, int Z) Cell, ((int Floor, int Top)? Above, (int Floor, int Top)? Under, (int Floor, int Top)? Face) Runs)> Columns(
        string part, IReadOnlyDictionary<(int X, int Z), (int Floor, int Top)> above,
        IReadOnlyDictionary<(int X, int Z), (int Floor, int Top)> under, IReadOnlyDictionary<(int X, int Z), int> bottoms)
    {
        int Bottom((int X, int Z) cell) => Math.Min(bottoms.GetValueOrDefault(cell, FloorY), FloorY);
        // What a column keeps over its roof's floor once the hall is cut under it: the ground that stood higher.
        (int Floor, int Top)? Over((int X, int Z) cell) =>
            above.TryGetValue(cell, out var run) && run.Top > RoofYAt(cell) ? (Math.Max(run.Floor, RoofYAt(cell)), run.Top) : null;

        switch (part)
        {
            case FloorPart:
                foreach (var (cell, top) in Floor) yield return (cell, (Over(cell), (Bottom(cell), top), null));
                break;
            case VoidPart:
                foreach (var cell in Void) yield return (cell, (Open.Contains(cell) ? null : Over(cell), null, null));
                break;
            case SurroundPart:
                foreach (var cell in Fill.Concat(Bedrock)) yield return (cell, (Over(cell), (Bottom(cell), RoofY), null));
                break;
            case RoofPart:
                var (lips, passages) = (new Dictionary<(int X, int Z), int>(), new Dictionary<(int X, int Z), int>());
                foreach (var entry in Entries)
                {
                    foreach (var cell in entry.Lip) lips[cell] = entry.LipFloorY;
                    foreach (var (cell, top) in entry.Passage) passages[cell] = top;
                }
                foreach (var cell in Roofed)
                {
                    var stands = Math.Max(above.TryGetValue(cell, out var run) ? run.Top : 0, RoofYAt(cell) + 1 + Cover);
                    (int Floor, int Top)? floor = passages.TryGetValue(cell, out var top) ? (Bottom(cell), top)
                        : under.TryGetValue(cell, out var stood) ? stood : null;
                    // A lower roof's column is the thing's from its slab to the hall's roof, where the hall sees it.
                    if (RoofYAt(cell) < RoofY)
                        yield return (cell, (stands > RoofY ? (RoofY, stands) : null, floor, (RoofYAt(cell), Math.Min(stands, RoofY))));
                    else yield return (cell, ((lips.GetValueOrDefault(cell, RoofYAt(cell)), stands), floor, null));
                }
                break;
            case FlightsPart:
                // A tread under the roof is the passage's floor; past it the column is the thing's tread and the sky.
                // The flat entry plate is ground: it levels the land that lies there and lays none.
                foreach (var entry in Entries)
                {
                    foreach (var (cell, top) in entry.Flight)
                        yield return entry.Passage.ContainsKey(cell)
                            ? (cell, (above.TryGetValue(cell, out var lip) ? lip : null, (Bottom(cell), top), null))
                            : (cell, (null, (Math.Min(Bottom(cell), top - 1), top), null));
                    foreach (var (cell, top) in entry.Place)
                        if (above.TryGetValue(cell, out var land))
                            yield return (cell, ((Math.Min(land.Floor, top - 1), top), null, null));
                }
                break;
            case CheeksPart:
                foreach (var entry in Entries)
                    foreach (var (cell, top) in entry.Cheeks)
                        if (above.TryGetValue(cell, out var land))
                            yield return (cell, (null, (Math.Min(land.Floor, top - 1), top), null));
                break;
        }
    }

    /// <summary>The lowest and the highest course at which a column's solid blocks differ between
    /// <paramref name="before"/> and <paramref name="after"/>, each the runs standing in it; null where none
    /// does.</summary>
    private static (int Floor, int TopCourse)? Changed((int Floor, int Top)?[] before, (int Floor, int Top)?[] after)
    {
        static bool Solid((int Floor, int Top)?[] runs, int y) => runs.Any(run => run is { } stands && stands.Floor <= y && y < stands.Top);
        var ends = before.Concat(after).Where(run => run is { } stands && stands.Top > stands.Floor).Select(run => run!.Value).ToList();
        if (ends.Count == 0) return null;
        var (low, high) = (ends.Min(run => run.Floor), ends.Max(run => run.Top) - 1);
        while (low <= high && Solid(before, low) == Solid(after, low)) low++;
        while (high >= low && Solid(before, high) == Solid(after, high)) high--;
        return low <= high ? (low, high) : null;
    }

    /// <summary>The cells round <paramref name="openings"/> the surround leaves open: those within
    /// <paramref name="wall"/> of an opening and farther from the rest of the hall, <paramref name="inside"/>
    /// without the openings, than both the opening reaches and the wall stands. An opening reaching no cell of the
    /// rest within its own extent leaves none.</summary>
    private static IEnumerable<(int X, int Z)> Unlined(IReadOnlySet<(int X, int Z)> inside, IReadOnlyList<HashSet<(int X, int Z)>> openings, int wall)
    {
        var rest = inside.Where(cell => !openings.Any(opening => opening.Contains(cell))).ToHashSet();
        foreach (var opening in openings)
        {
            var bounds = ColumnRect.Around(opening);
            var extent = Math.Max(bounds.Width, bounds.Depth);
            var reach = opening.Max(cell => Distance(cell, rest, extent));
            if (reach > extent) continue;
            var most = Math.Max(reach, wall);
            foreach (var cell in Grown(opening, wall))
                if (Distance(cell, rest, most) > most) yield return cell;
        }
    }

    /// <summary>The square distance from <paramref name="cell"/> to the nearest of <paramref name="to"/>, or
    /// <paramref name="most"/> + 1 where none lies within <paramref name="most"/>.</summary>
    private static int Distance((int X, int Z) cell, IReadOnlySet<(int X, int Z)> to, int most)
    {
        for (var ring = 0; ring <= most; ring++)
            for (var dx = -ring; dx <= ring; dx++)
                for (var dz = -ring; dz <= ring; dz++)
                    if ((Math.Abs(dx) == ring || Math.Abs(dz) == ring) && to.Contains((cell.X + dx, cell.Z + dz))) return ring;
        return most + 1;
    }

    private static readonly IReadOnlyList<(int, int)> Beside4 = Column.Steps(Neighbours.Four);

    /// <summary>The cells within square distance <paramref name="by"/> of <paramref name="cells"/>, themselves
    /// among them.</summary>
    private static HashSet<(int X, int Z)> Grown(IEnumerable<(int X, int Z)> cells, int by)
    {
        var grown = new HashSet<(int X, int Z)>();
        foreach (var (x, z) in cells)
            for (var dx = -by; dx <= by; dx++)
                for (var dz = -by; dz <= by; dz++) grown.Add((x + dx, z + dz));
        return grown;
    }
}
