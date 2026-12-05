using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Sketch;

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
/// <param name="Place">The flat place past the flight's outer end, each cell with its top, the last tread's.</param>
/// <param name="Cheeks">The cheek walls beside the treads past the surround, each cell with its top.</param>
public sealed record EnclosureEntry(
    string Shape, int Edge, IReadOnlyList<(int X, int Z)> Face, (int X, int Z) Out,
    IReadOnlyDictionary<(int X, int Z), int> Passage, int LipFloorY, int Rise,
    IReadOnlyDictionary<(int X, int Z), int> Flight, IReadOnlyDictionary<(int X, int Z), int> Place,
    IReadOnlyDictionary<(int X, int Z), int> Cheeks)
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
/// No void lies past the edge an entry opens on, so the fill and the bedrock end
/// <see cref="FillWidth"/> + <see cref="BedrockWidth"/> past the entry's face and the passage runs through
/// them, lined on both sides as the floor is.</para>
///
/// <para>Every y is the world's. A top is exclusive: a floor whose top is 11 has its highest block at
/// y 10.</para>
/// </summary>
/// <param name="Id">The id of the first of its shapes, in document order.</param>
/// <param name="Layer">The layer its shapes are drawn on; the roof and the ground over it are that layer's.</param>
/// <param name="Shapes">The ids of its shapes, in document order.</param>
/// <param name="FloorY">The y its floor, its fill and its bedrock stand from where no ground gives one.</param>
/// <param name="RoofY">The y of the roof's slab: the highest top of the floor and the clearance over it.</param>
/// <param name="Cover">The least depth of ground over the roof's slab.</param>
/// <param name="Floor">The floor's cells, each with its top.</param>
/// <param name="Void">The cells of the void beside the floor: air from the bottom to the roof.</param>
/// <param name="Fill">The cells of the fill round floor and void: solid from the bottom to the roof.</param>
/// <param name="Bedrock">The cells of the bedrock ring round the fill.</param>
/// <param name="Entries">The entries through the surround.</param>
/// <param name="Through">The last of <see cref="Parts"/> the build lays; null lays every part.</param>
public sealed record Enclosure(
    string Id, string Layer, IReadOnlyList<string> Shapes, int FloorY, int RoofY, int Cover,
    IReadOnlyDictionary<(int X, int Z), int> Floor,
    IReadOnlySet<(int X, int Z)> Void, IReadOnlySet<(int X, int Z)> Fill, IReadOnlySet<(int X, int Z)> Bedrock,
    IReadOnlyList<EnclosureEntry> Entries, string? Through = null)
{
    /// <summary>How wide the void beside the floor is.</summary>
    public const int VoidWidth = 3;
    /// <summary>How wide the fill round floor and void is.</summary>
    public const int FillWidth = 2;
    /// <summary>How wide the bedrock ring round the fill is.</summary>
    public const int BedrockWidth = 1;
    /// <summary>The least clearance of the roof over the highest top of the floor, and the one a shape stating
    /// none takes.</summary>
    public const int LeastClearance = 13;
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
    /// <summary>How long the flat place past a flight's outer end is, along the flight.</summary>
    public const int PlaceLength = 4;
    /// <summary>How wide a cheek wall is, across the flight it stands beside.</summary>
    public const int CheekWidth = 3;

    /// <summary>The floor: the lane solid to its top, with the air over it to the roof.</summary>
    public const string FloorPart = "floor";
    /// <summary>The void beside the floor.</summary>
    public const string VoidPart = "void";
    /// <summary>The surround: the fill and the bedrock ring.</summary>
    public const string SurroundPart = "surround";
    /// <summary>The roof's slab with its cover, the passages and the lip over each.</summary>
    public const string RoofPart = "roof";

    /// <summary>The flights: each entry's treads cut open to the sky past the roof, and the flat place past
    /// each flight's outer end.</summary>
    public const string FlightsPart = "flights";
    /// <summary>The cheek walls beside each flight that climbs out.</summary>
    public const string CheeksPart = "cheeks";

    /// <summary>The parts an enclosure is laid in, in order, each a stage of the ground.</summary>
    public static readonly string[] Parts = [FloorPart, VoidPart, SurroundPart, RoofPart, FlightsPart, CheeksPart];

    /// <summary>The layer the floor, the fill and the bedrock ring are laid on: a made layer of the enclosure's
    /// own, under the layer its shapes are drawn on.</summary>
    public string MadeLayer => $"enclosure {Id}";

    /// <summary>The name of the stage <paramref name="part"/> is laid as.</summary>
    public string StageOf(string part) => $"enclose {Id} {part}";

    /// <summary>The parts this enclosure is laid in: <see cref="Parts"/> up to <see cref="Through"/>, the
    /// flights where an entry has one and the cheeks where a flight has them.</summary>
    public IReadOnlyList<string> Laid =>
        [.. (Through is { } last && Array.IndexOf(Parts, last) is >= 0 and var at ? Parts[..(at + 1)] : Parts)
            .Where(part => part switch
            {
                FlightsPart => Entries.Any(entry => entry.Flight.Count > 0),
                CheeksPart => Entries.Any(entry => entry.Cheeks.Count > 0),
                _ => true,
            })];

    /// <summary>Every cell under the roof: the floor, the void, the fill, the bedrock ring and the passages.</summary>
    public IEnumerable<(int X, int Z)> Roofed =>
        Floor.Keys.Concat(Void).Concat(Fill).Concat(Bedrock).Concat(Entries.SelectMany(entry => entry.Passage.Keys)).Distinct();

    /// <summary>The hall: the floor and the void beside it, the cells whose air the surround and the roof close.</summary>
    public IEnumerable<(int X, int Z)> Hall => Floor.Keys.Concat(Void);

    /// <summary>The runs of this enclosure that are bedrock, each from its floor y to its top y, the top
    /// exclusive: the bedrock ring from the floor of its run in <paramref name="columns"/> to the roof's floor,
    /// and the roof's slab, one block thick over every cell under the roof. A part that is not laid has none.</summary>
    public IEnumerable<ColumnSegment> BedrockRuns(IEnumerable<ColumnSegment> columns)
    {
        if (Laid.Contains(SurroundPart))
            foreach (var run in columns.Where(run => run.Layer == MadeLayer && run.YTop == RoofY && Bedrock.Contains(run.Cell)))
                yield return run;
        if (Laid.Contains(RoofPart))
            foreach (var cell in Roofed)
                yield return new ColumnSegment(cell.X, cell.Z, RoofY, RoofY + 1, Layer);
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
        if (shape.Clearance is { } clearance && clearance < LeastClearance)
            return $"states a `clearance` of {clearance}, and a roof stands {LeastClearance} or more over the floor";
        if (shape.Cover is { } cover && cover is < 1 or > CoverDepth)
            return $"states a `cover` of {cover}, and a roof's cover is 1 to {CoverDepth} deep";
        if (shape.Through is { } through && !Parts.Contains(through))
            return $"states `through: {through}`, which is not one of {string.Join(", ", Parts)}";
        var cells = SketchRasterizer.CellsOfRing(SketchRasterizer.RingOf(shape)).ToHashSet();
        var entries = shape.Entries ?? [];
        for (var at = 0; at < entries.Count; at++)
            if (Opening(shape, entries[at], cells).Why is { } why) return $"states an entry ({at + 1}) {why}";
        return null;
    }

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
    /// <paramref name="baseY"/> the layer's.</summary>
    internal static List<Enclosure> Of(string layer, int baseY,
                                      IReadOnlyList<(SketchShape Shape, IReadOnlyDictionary<(int X, int Z), int> Tops)> shapes)
    {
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

            // No void lies past the line of an edge an entry opens on, along that edge and the void's width
            // to either end of it.
            var entries = new List<(SketchShape Shape, SketchEntry Entry, List<(int X, int Z)> Face, (int X, int Z) Out)>();
            var kept = new HashSet<(int X, int Z)>();
            foreach (var (shape, tops) in own)
                foreach (var entry in shape.Entries ?? [])
                {
                    var (face, step, along, _) = Opening(shape, entry, tops.Keys.ToHashSet());
                    entries.Add((shape, entry, face, step));
                    for (var past = 1; past <= VoidWidth; past++)
                        for (var at = along.First - VoidWidth; at <= along.Last + VoidWidth; at++)
                            kept.Add(step.X == 0 ? (at, face[0].Z + past * step.Z) : (face[0].X + past * step.X, at));
                }
            var hollow = Grown(floor.Keys, VoidWidth).Where(cell => !floor.ContainsKey(cell) && !kept.Contains(cell)).ToHashSet();

            // A passage runs from the entry's face through the surround's width. The fill and the bedrock are
            // measured round it as round the floor, so its sides are lined, and they end at its outer end.
            var roofY = floor.Values.Max() + own.Max(member => member.Shape.Clearance ?? LeastClearance);
            var wall = FillWidth + BedrockWidth;
            var derived = new List<EnclosureEntry>();
            var beyond = new HashSet<(int X, int Z)>();
            foreach (var (shape, entry, face, step) in entries)
            {
                var passage = new Dictionary<(int X, int Z), int>();
                foreach (var from in face)
                    for (var past = 1; past <= wall; past++)
                    {
                        var cell = (from.X + past * step.X, from.Z + past * step.Z);
                        if (floor.ContainsKey(cell) || hollow.Contains(cell)) break;
                        passage[cell] = floor[from];
                    }
                var (first, last) = step.X == 0
                    ? (face.Min(cell => cell.X), face.Max(cell => cell.X))
                    : (face.Min(cell => cell.Z), face.Max(cell => cell.Z));
                for (var past = wall + 1; past <= 2 * wall; past++)
                    for (var at = first - wall; at <= last + wall; at++)
                        beyond.Add(step.X == 0 ? (at, face[0].Z + past * step.Z) : (face[0].X + past * step.X, at));
                // The flight's treads run out from the face, each a block from the last; the flat place lies
                // past the last at its height; a cheek wall stands either side of the
                // treads past the surround, its top a line from a block over the roof's cover to the last tread.
                var rise = entry.Rise ?? 0;
                var length = TreadLength * Math.Abs(rise);
                var (flight, place, cheeks) = (new Dictionary<(int X, int Z), int>(), new Dictionary<(int X, int Z), int>(), new Dictionary<(int X, int Z), int>());
                foreach (var from in face)
                    for (var past = 1; rise != 0 && past <= Math.Max(length, wall) + PlaceLength; past++)
                    {
                        var cell = (from.X + past * step.X, from.Z + past * step.Z);
                        var tread = Math.Min(Math.Abs(rise), past / TreadLength);
                        if (past > Math.Max(length, wall)) place[cell] = floor[from] + rise;
                        else flight[cell] = floor[from] + Math.Sign(rise) * tread;
                    }
                if (rise > 0 && length > wall)
                {
                    var over = roofY + 1 + own.Max(member => member.Shape.Cover ?? CoverDepth);
                    foreach (var (from, side) in new[] { (face[0], -1), (face[^1], 1) })
                        for (var across = 1; across <= CheekWidth; across++)
                            for (var past = wall + 1; past <= length; past++)
                            {
                                var head = floor[from] + rise - 1;
                                var course = (int)Math.Round(over + (double)(past - wall) / (length - wall) * (head - over));
                                var beside = step.X == 0 ? (from.X + side * across, from.Z) : (from.X, from.Z + side * across);
                                cheeks[(beside.Item1 + past * step.X, beside.Item2 + past * step.Z)] = course + 1;
                            }
                }
                derived.Add(new EnclosureEntry(shape.Id, entry.Edge, face, step, passage, roofY - (entry.Lip ?? LipHeight),
                                               rise, flight, place, cheeks));
            }

            var inside = floor.Keys.Concat(hollow).Concat(derived.SelectMany(entry => entry.Passage.Keys)).ToHashSet();
            var lined = Grown(inside, FillWidth);
            var fill = lined.Where(cell => !inside.Contains(cell) && !beyond.Contains(cell)).ToHashSet();
            var bedrock = Grown(inside, wall).Where(cell => !lined.Contains(cell) && !beyond.Contains(cell)).ToHashSet();

            // A tread, a flat place or a cheek wall lies outside the surround: under the roof only the passage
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
                own.Max(member => member.Shape.Cover ?? CoverDepth), floor, hollow, fill, bedrock, derived,
                own.Select(member => member.Shape.Through).FirstOrDefault(through => through is not null)));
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
            Floor = Topped(Floor), Void = Carried(Void), Fill = Carried(Fill), Bedrock = Carried(Bedrock),
            Entries = [.. Entries.Select(entry =>
            {
                var from = entry.Face[0];
                var (at, beyond) = (carry(from), carry((from.X + entry.Out.X, from.Z + entry.Out.Z)));
                return entry with
                {
                    Face = [.. entry.Face.Select(carry)], Out = (beyond.X - at.X, beyond.Z - at.Z),
                    Passage = Topped(entry.Passage), Flight = Topped(entry.Flight), Place = Topped(entry.Place),
                    Cheeks = Topped(entry.Cheeks),
                };
            })],
        };
    }

    /// <summary>Lays <paramref name="enclosures"/> into <paramref name="segments"/>, part by part, and answers one
    /// stage per part laid with the courses it changed per column. Each entry is a drawn enclosure with its
    /// images, laid together. A column's run on the enclosure's layer is cut at the roof: what stands over the
    /// roof's floor stays that layer's, and the floor, the fill and the bedrock ring under it are runs of
    /// <see cref="MadeLayer"/>.</summary>
    internal static List<GroundStage> Lay(List<ColumnSegment> segments, IReadOnlyList<IReadOnlyList<Enclosure>> enclosures)
    {
        var stages = new List<GroundStage>();
        var none = new HashSet<(int X, int Z)>();
        foreach (var copies in enclosures)
        {
            var drawn = copies[0];
            var touched = copies.SelectMany(copy => copy.Touched).ToHashSet();
            var above = new Dictionary<(int X, int Z), (int Floor, int Top)>();
            foreach (var run in segments.Where(run => run.Layer == drawn.Layer && touched.Contains(run.Cell)))
                above[run.Cell] = above.TryGetValue(run.Cell, out var held)
                    ? (Math.Min(held.Floor, run.YFloor), Math.Max(held.Top, run.YTop))
                    : (run.YFloor, run.YTop);
            segments.RemoveAll(run => run.Layer == drawn.Layer && touched.Contains(run.Cell));
            var bottoms = above.ToDictionary(run => run.Key, run => run.Value.Floor);
            var under = new Dictionary<(int X, int Z), (int Floor, int Top)>();

            foreach (var part in drawn.Laid)
            {
                var courses = new Dictionary<(int X, int Z), (int Floor, int TopCourse)>();
                foreach (var copy in copies)
                    foreach (var (cell, runs) in copy.Columns(part, above, under, bottoms))
                    {
                        var changed = Changed([above.GetValueOrDefault(cell), under.GetValueOrDefault(cell)], [runs.Above, runs.Under]);
                        Put(above, cell, runs.Above);
                        Put(under, cell, runs.Under);
                        if (changed is not { } span) continue;
                        courses[cell] = courses.TryGetValue(cell, out var known)
                            ? (Math.Min(known.Floor, span.Floor), Math.Max(known.TopCourse, span.TopCourse))
                            : span;
                    }
                stages.Add(new GroundStage(drawn.StageOf(part), courses, GroundStageKind.Enclosure, Held: true, none));
            }

            foreach (var (cell, run) in above) segments.Add(new ColumnSegment(cell.X, cell.Z, run.Floor, run.Top, drawn.Layer));
            foreach (var (cell, run) in under) segments.Add(new ColumnSegment(cell.X, cell.Z, run.Floor, run.Top, drawn.MadeLayer));
        }
        return stages;

        static void Put(Dictionary<(int X, int Z), (int Floor, int Top)> runs, (int X, int Z) cell, (int Floor, int Top)? run)
        {
            if (run is { } stands && stands.Top > stands.Floor) runs[cell] = stands;
            else runs.Remove(cell);
        }
    }

    /// <summary>Every cell a part of this enclosure writes.</summary>
    private IEnumerable<(int X, int Z)> Touched =>
        Roofed.Concat(Entries.SelectMany(entry => entry.Flight.Keys.Concat(entry.Place.Keys).Concat(entry.Cheeks.Keys)));

    /// <summary>The columns <paramref name="part"/> lays: per cell, the run of the enclosure's layer over the
    /// roof's floor and the run of <see cref="MadeLayer"/> under it, either null where none stands.
    /// <paramref name="above"/> and <paramref name="under"/> are the two as they stand, and
    /// <paramref name="bottoms"/> the y each column's ground stood from before any part was laid.</summary>
    private IEnumerable<((int X, int Z) Cell, ((int Floor, int Top)? Above, (int Floor, int Top)? Under) Runs)> Columns(
        string part, IReadOnlyDictionary<(int X, int Z), (int Floor, int Top)> above,
        IReadOnlyDictionary<(int X, int Z), (int Floor, int Top)> under, IReadOnlyDictionary<(int X, int Z), int> bottoms)
    {
        int Bottom((int X, int Z) cell) => Math.Min(bottoms.GetValueOrDefault(cell, FloorY), FloorY);
        // What a column keeps over the roof's floor once the hall is cut under it: the ground that stood higher.
        (int Floor, int Top)? Over((int X, int Z) cell) =>
            above.TryGetValue(cell, out var run) && run.Top > RoofY ? (Math.Max(run.Floor, RoofY), run.Top) : null;

        switch (part)
        {
            case FloorPart:
                foreach (var (cell, top) in Floor) yield return (cell, (Over(cell), (Bottom(cell), top)));
                break;
            case VoidPart:
                foreach (var cell in Void) yield return (cell, (Over(cell), null));
                break;
            case SurroundPart:
                foreach (var cell in Fill.Concat(Bedrock)) yield return (cell, (Over(cell), (Bottom(cell), RoofY)));
                break;
            case RoofPart:
                var lips = new Dictionary<(int X, int Z), (int Lip, int Top)>();
                foreach (var entry in Entries)
                    foreach (var (cell, top) in entry.Passage) lips[cell] = (entry.LipFloorY, top);
                foreach (var cell in Roofed)
                {
                    var stands = Math.Max(above.TryGetValue(cell, out var run) ? run.Top : 0, RoofY + 1 + Cover);
                    yield return lips.TryGetValue(cell, out var lip)
                        ? (cell, ((lip.Lip, stands), (Bottom(cell), lip.Top)))
                        : (cell, ((RoofY, stands), under.TryGetValue(cell, out var floor) ? floor : null));
                }
                break;
            case FlightsPart:
                // A tread under the roof is the passage's floor; past it the column is the tread and the sky.
                // The flat place levels the land that lies there and lays none.
                foreach (var entry in Entries)
                {
                    foreach (var (cell, top) in entry.Flight)
                        yield return entry.Passage.ContainsKey(cell)
                            ? (cell, (above.TryGetValue(cell, out var lip) ? lip : null, (Bottom(cell), top)))
                            : (cell, ((Math.Min(Bottom(cell), top - 1), top), null));
                    foreach (var (cell, top) in entry.Place)
                        if (above.TryGetValue(cell, out var land))
                            yield return (cell, ((Math.Min(land.Floor, top - 1), top), null));
                }
                break;
            case CheeksPart:
                foreach (var entry in Entries)
                    foreach (var (cell, top) in entry.Cheeks)
                        if (above.TryGetValue(cell, out var land))
                            yield return (cell, ((Math.Min(land.Floor, top - 1), top), null));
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

    private static readonly (int, int)[] Beside4 = [(1, 0), (-1, 0), (0, 1), (0, -1)];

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
