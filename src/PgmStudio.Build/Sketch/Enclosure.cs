using PgmStudio.Build.Lay;
using PgmStudio.World;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Sketch;

/// <summary>One entry of an <see cref="Enclosure"/>: where it opens, its passage, its flight and its cheek walls.</summary>
/// <param name="Shape">The id of the shape that states the entry.</param>
/// <param name="Edge">The edge of that shape's outline it opens on.</param>
/// <param name="Frame">Local x runs across the opening, local z out of the enclosure.</param>
/// <param name="Width">How many cells wide it opens.</param>
/// <param name="Passage">The way through the surround, each cell with its floor's top.</param>
/// <param name="LipFloorY">The y the lip over the passage hangs down to.</param>
/// <param name="Rise">The blocks its flight climbs going out, negative down, 0 for none.</param>
/// <param name="Flight">The flight's treads from the opening out, each cell with its top.</param>
/// <param name="Place">The flat plate past the flight, each cell with its top.</param>
/// <param name="Cheeks">The walls beside the treads, each cell with its top.</param>
/// <param name="Lip">The cells the lip hangs over, from wall to wall.</param>
public sealed record EnclosureEntry(
    string Shape, int Edge, Frame Frame, int Width,
    IReadOnlyDictionary<(int X, int Z), int> Passage, int LipFloorY, int Rise,
    IReadOnlyDictionary<(int X, int Z), int> Flight, IReadOnlyDictionary<(int X, int Z), int> Place,
    IReadOnlyDictionary<(int X, int Z), int> Cheeks, IReadOnlySet<(int X, int Z)> Lip)
{
    /// <summary>The floor cells the entry opens from, across its width.</summary>
    public IReadOnlyList<(int X, int Z)> Face => [.. Enumerable.Range(0, Width).Select(along => Frame.ToMap(new Column(along, -1)))];

    /// <summary>The step out of the enclosure.</summary>
    public (int X, int Z) Out => Frame.Turn.Direction(0, 1);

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



    /// <summary>The parts an enclosure is laid in, in order, each a stage of the ground.</summary>
    public static readonly string[] Parts = [StampParts.Treads, StampParts.Plates, StampParts.Floor, StampParts.Void, StampParts.Surround, StampParts.Roof, StampParts.Flights, StampParts.Cheeks];

    /// <summary>The parts laid among the first steps, before any standing shape; the rest are laid after the ground's fixes.</summary>
    public static readonly string[] FirstParts = [StampParts.Treads, StampParts.Plates];

    /// <summary>The thing this enclosure is, derived from its touching floors, under its id.</summary>
    public BoardThing Thing => new(Id, PieceKinds.Enclosure, Layers);

    /// <summary>The piece of <see cref="Thing"/>, which every copy shares.</summary>
    public PieceId Piece => new(PieceKinds.Enclosure, Id, 0);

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

    /// <summary>The move its <paramref name="part"/> is laid by, no column moved yet.</summary>
    public GroundMove MoveOf(string part) => new(GroundKinds.Enclosure, new PieceId(PieceKinds.Shape, Id, 0), part);

    /// <summary>The parts this enclosure is laid in: <see cref="Parts"/> up to <see cref="Through"/>, each where an
    /// entry has its cells.</summary>
    public IReadOnlyList<string> Laid =>
        [.. (Through is { } last && Array.IndexOf(Parts, last) is >= 0 and var at ? Parts[..(at + 1)] : Parts)
            .Where(part => part switch
            {
                StampParts.Treads => Entries.Any(entry => entry.Flight.Keys.Any(cell => !entry.Passage.ContainsKey(cell)) || entry.Cheeks.Count > 0),
                StampParts.Plates => Entries.Any(entry => entry.Place.Count > 0),
                StampParts.Flights => Entries.Any(entry => entry.Flight.Count > 0),
                StampParts.Cheeks => Entries.Any(entry => entry.Cheeks.Count > 0),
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
        if (Laid.Contains(StampParts.Surround))
            foreach (var run in columns.Where(run => run.Layer == PartsLayer && run.YTop == RoofY && Bedrock.Contains(run.Cell)))
                yield return run;
        if (Laid.Contains(StampParts.Roof))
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

    private static (Frame Frame, Span Edge, string? Why) Opening(SketchShape shape, SketchEntry? entry, IReadOnlySet<(int X, int Z)> cells)
    {
        (Frame, Span, string?) Not(string why) => (default, default, why);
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

        var (firstX, firstZ, pastX, pastZ) = (First(Math.Min(from[0], to[0])), First(Math.Min(from[1], to[1])),
            First(Math.Max(from[0], to[0])), First(Math.Max(from[1], to[1])));
        var before = alongX ? new ColumnRect(firstX, firstZ - 1, pastX, firstZ) : new ColumnRect(firstX - 1, firstZ, firstX, pastZ);
        var after = alongX ? before.Shifted(0, 1) : before.Shifted(1, 0);
        var (inBefore, inAfter) = (Columns.Of(before).Count(cell => cells.Contains(cell)), Columns.Of(after).Count(cell => cells.Contains(cell)));
        if (inBefore == inAfter) return Not($"on edge {entry.Edge}, which has no floor on one side of it alone");
        if (entry.Width < 1 || entry.Width > before.Area)
            return Not($"with a `width` of {entry.Width}, and edge {entry.Edge} is {before.Area} blocks long");
        var side = (alongX, inBefore > inAfter) switch
        {
            (true, true) => Side.South,
            (true, false) => Side.North,
            (false, true) => Side.East,
            (false, false) => Side.West,
        };
        var start = (before.Area - entry.Width) / 2;
        var frame = new Frame(new Column(start, 0)).Then(Frame.OfSide(inBefore > inAfter ? before : after, side));
        if (Enumerable.Range(0, entry.Width).Any(along => !cells.Contains(frame.ToMap(new Column(along, -1)))))
            return Not($"on edge {entry.Edge}, whose floor does not reach it across the entry's width");
        return (frame, new Span(-start, before.Area - start), null);

        // PGM reads a block by its centre.
        static int First(double line) => (int)Math.Ceiling(line - 0.5);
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
            var entries = new List<(SketchShape Shape, SketchEntry Entry, Frame Frame)>();
            var kept = new HashSet<(int X, int Z)>();
            foreach (var (shape, tops) in own)
                foreach (var entry in shape.Entries ?? [])
                {
                    // A hole the layer cuts across an entry's face leaves it opening on no floor, and it is not laid.
                    var (frame, edge, why) = Opening(shape, entry, tops.Keys.ToHashSet());
                    if (why is not null) continue;
                    entries.Add((shape, entry, frame));
                    foreach (var cell in Columns.Of(frame.ToMap(new ColumnRect(edge.Min - VoidWidth, 0, edge.Max + VoidWidth, VoidWidth)))) kept.Add(cell);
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
            foreach (var (shape, entry, frame) in entries)
            {
                var width = entry.Width;
                (int X, int Z) At(int along, int past) => frame.ToMap(new Column(along, past));
                bool Hollow(int along, int past) => hollow.Contains(At(along, past));

                var passage = new Dictionary<(int X, int Z), int>();
                for (var along = 0; along < width; along++)
                    for (var past = 0; past < wall && !floor.ContainsKey(At(along, past)) && !Hollow(along, past); past++)
                        passage[At(along, past)] = floor[At(along, -1)];

                // The lip spans the passage's rows from wall to wall: the passage and the void either side of it.
                // The surround ends past it, and the void past its rows is open to the sky.
                var lip = new HashSet<(int X, int Z)>(passage.Keys);
                var across = new Span(0, width);
                for (var past = 0; past < wall; past++)
                {
                    for (var along = 0; along < width; along++)
                        if (Hollow(along, past)) lip.Add(At(along, past));
                    var (low, high) = (0, width);
                    while (Hollow(low - 1, past)) lip.Add(At(--low, past));
                    for (; Hollow(high, past); high++) lip.Add(At(high, past));
                    across = across.Around(new Span(low, high));
                }
                across = new Span(across.Min - wall, across.Max + wall);
                foreach (var cell in Columns.Of(frame.ToMap(new ColumnRect(across.Min, wall, across.Max, 2 * wall)))) beyond.Add(cell);
                open.UnionWith(hollow.Where(cell => frame.ToLocal(cell) is var local && local.Z >= wall && across.Contains(local.X)));

                // The flight's treads run out from the face, each a block from the last; the flat entry plate lies
                // past the last at its height; a cheek wall stands either side of the treads past the surround,
                // on the far side of any void beside them, in the form the entry states.
                var rise = entry.Rise ?? 0;
                var length = TreadLength * Math.Abs(rise);
                var foot = Math.Max(length, wall);
                var (flight, place, cheeks) = (new Dictionary<(int X, int Z), int>(), new Dictionary<(int X, int Z), int>(), new Dictionary<(int X, int Z), int>());
                for (var along = 0; rise != 0 && along < width; along++)
                {
                    var level = floor[At(along, -1)];
                    for (var past = 0; past < foot; past++)
                        flight[At(along, past)] = level + Math.Sign(rise) * Math.Min(Math.Abs(rise), (past + 1) / TreadLength);
                    for (var past = foot; past < foot + (entry.Place ?? LeastPlaceLength); past++) place[At(along, past)] = level + rise;
                }
                var form = entry.Cheeks ?? AngledCheeks;
                if (rise > 0 && length > wall && form != NoCheeks)
                {
                    var over = shapeRoof[shape.Id] + 1 + own.Max(member => member.Shape.Cover ?? CoverDepth);
                    foreach (var (beside, away) in new[] { (0, -1), (width - 1, 1) })
                    {
                        var head = floor[At(beside, -1)] + rise - 1;
                        var anchor = Math.Max(over + wall, head + length) - 1;
                        for (var past = wall; form == LevelCheeks ? past < length : anchor - past >= head; past++)
                        {
                            var course = form == LevelCheeks ? (entry.CheekHeight is { } height ? head + height : over - 1) : anchor - past;
                            var clear = beside + away;
                            while (Hollow(clear, past)) clear += away;
                            for (var thick = 0; thick < CheekWidth; thick++) cheeks[At(clear + away * thick, past)] = course + 1;
                        }
                    }
                }
                derived.Add(new EnclosureEntry(shape.Id, entry.Edge, frame, width, passage, shapeRoof[shape.Id] - (entry.Lip ?? LipHeight),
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

    /// <summary>This enclosure set into <paramref name="image"/>, one of the frames the board's fold copies it to.</summary>
    internal Enclosure Image(Frame image)
    {
        HashSet<(int X, int Z)> Carried(IEnumerable<(int X, int Z)> cells) => [.. cells.Select(cell => image.ToMap(cell))];
        Dictionary<(int X, int Z), int> Topped(IReadOnlyDictionary<(int X, int Z), int> tops) =>
            tops.ToDictionary(top => ((int X, int Z))image.ToMap(top.Key), top => top.Value);
        return this with
        {
            Floor = Topped(Floor), LowerRoofs = LowerRoofs is null ? null : Topped(LowerRoofs), Void = Carried(Void), Open = Carried(Open), Fill = Carried(Fill), Bedrock = Carried(Bedrock),
            Entries = [.. Entries.Select(entry => entry with
            {
                Frame = entry.Frame.Then(image),
                Passage = Topped(entry.Passage), Flight = Topped(entry.Flight), Place = Topped(entry.Place),
                Cheeks = Topped(entry.Cheeks), Lip = Carried(entry.Lip),
            })],
        };
    }

    /// <summary>Lays the parts past <see cref="FirstParts"/> of <paramref name="enclosures"/> into <paramref name="segments"/>, answering one stage per part laid.</summary>
    internal static List<GroundMove> Lay(List<ColumnSegment> segments, IReadOnlyList<IReadOnlyList<Enclosure>> enclosures)
    {
        var stages = new List<GroundMove>();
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
            var standing = SketchRasterizer.Courses(segments.Where(run => touched.Contains(run.Cell)));
            var bottoms = above.ToDictionary(run => run.Key, run => run.Value.Floor);
            var under = new Dictionary<(int X, int Z), (int Floor, int Top)>();
            var faces = new Dictionary<(int X, int Z), (int Floor, int Top)>();

            foreach (var part in later)
            {
                var moved = new List<((int X, int Z) Cell, CourseSet Before, CourseSet After)>();
                foreach (var copy in copies)
                    foreach (var (cell, runs) in copy.LaidBy(part, above, under, bottoms))
                    {
                        var others = standing.GetValueOrDefault(cell);
                        var before = Solid([above.GetValueOrDefault(cell), under.GetValueOrDefault(cell), faces.GetValueOrDefault(cell)]).Union(others);
                        Put(above, cell, runs.Above);
                        Put(under, cell, runs.Under);
                        Put(faces, cell, runs.Face);
                        moved.Add((cell, before, Solid([runs.Above, runs.Under, runs.Face]).Union(others)));
                    }
                stages.Add((drawn.MoveOf(part) with { Hold = GroundHold.Structure }).Between(moved));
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

    private IEnumerable<((int X, int Z) Cell, ((int Floor, int Top)? Above, (int Floor, int Top)? Under, (int Floor, int Top)? Face) Runs)> LaidBy(
        string part, IReadOnlyDictionary<(int X, int Z), (int Floor, int Top)> above,
        IReadOnlyDictionary<(int X, int Z), (int Floor, int Top)> under, IReadOnlyDictionary<(int X, int Z), int> bottoms)
    {
        int Bottom((int X, int Z) cell) => Math.Min(bottoms.GetValueOrDefault(cell, FloorY), FloorY);
        // What a column keeps over its roof's floor once the hall is cut under it: the ground that stood higher.
        (int Floor, int Top)? Over((int X, int Z) cell) =>
            above.TryGetValue(cell, out var run) && run.Top > RoofYAt(cell) ? (Math.Max(run.Floor, RoofYAt(cell)), run.Top) : null;

        switch (part)
        {
            case StampParts.Floor:
                foreach (var (cell, top) in Floor) yield return (cell, (Over(cell), (Bottom(cell), top), null));
                break;
            case StampParts.Void:
                foreach (var cell in Void) yield return (cell, (Open.Contains(cell) ? null : Over(cell), null, null));
                break;
            case StampParts.Surround:
                foreach (var cell in Fill.Concat(Bedrock)) yield return (cell, (Over(cell), (Bottom(cell), RoofY), null));
                break;
            case StampParts.Roof:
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
            case StampParts.Flights:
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
            case StampParts.Cheeks:
                foreach (var entry in Entries)
                    foreach (var (cell, top) in entry.Cheeks)
                        if (above.TryGetValue(cell, out var land))
                            yield return (cell, (null, (Math.Min(land.Floor, top - 1), top), null));
                break;
        }
    }

    private static CourseSet Solid((int Floor, int Top)?[] runs) =>
        runs.Aggregate(default(CourseSet), (solid, run) => run is { } stands ? solid.Union(CourseSet.Span(stands.Floor, stands.Top - 1)) : solid);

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
