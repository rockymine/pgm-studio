using PgmStudio.Build.Sketch;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Lay;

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
    IReadOnlyDictionary<Column, int> Passage, int LipFloorY, int Rise,
    IReadOnlyDictionary<Column, int> Flight, IReadOnlyDictionary<Column, int> Place,
    IReadOnlyDictionary<Column, int> Cheeks, IReadOnlySet<Column> Lip)
{
    /// <summary>The floor cells the entry opens from, across its width.</summary>
    public IReadOnlyList<Column> Face => [.. Enumerable.Range(0, Width).Select(along => Frame.ToMap(new Column(along, -1)))];

    /// <summary>The treads at the flight's outer end: those with no tread past them.</summary>
    public IEnumerable<Column> Head => Flight.Keys.Where(cell => !Flight.ContainsKey(cell.Toward(Side.South.Turned(Frame.Turn))));
}

/// <summary>An underground section, grown outward from the floor that touching <c>enclose</c> shapes draw, every top exclusive.</summary>
/// <param name="Id">The id of its first shape.</param>
/// <param name="Layer">The layer its shapes are drawn on, and its roof's.</param>
/// <param name="Shapes">The ids of its shapes, in document order.</param>
/// <param name="FloorY">The y it stands from where no ground gives one.</param>
/// <param name="RoofY">The y of the roof's slab.</param>
/// <param name="Cover">The least depth of ground over the slab.</param>
/// <param name="Floor">The floor's cells, each with its top.</param>
/// <param name="Void">The cells of air from the bottom to the roof.</param>
/// <param name="Open">The cells of the void under no roof.</param>
/// <param name="Fill">The solid cells round floor and void.</param>
/// <param name="Bedrock">The cells of the ring round the fill and of the cores.</param>
/// <param name="Entries">The entries through the surround.</param>
/// <param name="Through">The last of <see cref="Parts"/> laid, or null for every part.</param>
/// <param name="LowerRoofs">The floor cells under a lower roof, each with its slab's y.</param>
public sealed record Enclosure(
    string Id, string Layer, IReadOnlyList<string> Shapes, int FloorY, int RoofY, int Cover,
    IReadOnlyDictionary<Column, int> Floor,
    IReadOnlySet<Column> Void, IReadOnlySet<Column> Open,
    IReadOnlySet<Column> Fill, IReadOnlySet<Column> Bedrock,
    IReadOnlyList<EnclosureEntry> Entries, string? Through = null,
    IReadOnlyDictionary<Column, int>? LowerRoofs = null)
{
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

    /// <summary>Every cell its <see cref="Thing"/> writes, with the layer it is written under: <see cref="PartsLayer"/>
    /// or <see cref="LowerRoofLayer"/>.</summary>
    public IEnumerable<(string Layer, Column Cell)> ThingCells =>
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
    public int RoofYAt(Column cell) => LowerRoofs?.GetValueOrDefault(cell, RoofY) ?? RoofY;

    /// <summary>Every cell under the roof: the floor, the void that is not open, the fill, the bedrock and the
    /// passages.</summary>
    public IEnumerable<Column> Roofed =>
        Floor.Keys.Concat(Void.Where(cell => !Open.Contains(cell))).Concat(Fill).Concat(Bedrock)
            .Concat(Entries.SelectMany(entry => entry.Passage.Keys)).Distinct();

    /// <summary>The hall: the floor and the void beside it, the cells whose air the surround and the roof close.</summary>
    public IEnumerable<Column> Hall => Floor.Keys.Concat(Void);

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

    /// <summary>This enclosure set into <paramref name="image"/>, one of the frames the board's fold copies it to.</summary>
    internal Enclosure Image(Frame image)
    {
        HashSet<Column> Carried(IEnumerable<Column> cells) => [.. cells.Select(cell => image.ToMap(cell))];
        Dictionary<Column, int> Topped(IReadOnlyDictionary<Column, int> tops) =>
            tops.ToDictionary(top => (Column)image.ToMap(top.Key), top => top.Value);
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
            var above = new Dictionary<Column, (int Floor, int Top)>();
            foreach (var run in segments.Where(run => run.Layer == drawn.Layer && touched.Contains(run.Cell)))
                above[run.Cell] = above.TryGetValue(run.Cell, out var held)
                    ? (Math.Min(held.Floor, run.YFloor), Math.Max(held.Top, run.YTop))
                    : (run.YFloor, run.YTop);
            segments.RemoveAll(run => run.Layer == drawn.Layer && touched.Contains(run.Cell));
            var standing = SketchRasterizer.Courses(segments.Where(run => touched.Contains(run.Cell)));
            var bottoms = above.ToDictionary(run => run.Key, run => run.Value.Floor);
            var under = new Dictionary<Column, (int Floor, int Top)>();
            var faces = new Dictionary<Column, (int Floor, int Top)>();

            foreach (var part in later)
            {
                var moved = new List<(Column Cell, CourseSet Before, CourseSet After)>();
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

        static void Put(Dictionary<Column, (int Floor, int Top)> runs, Column cell, (int Floor, int Top)? run)
        {
            if (run is { } stands && stands.Top > stands.Floor) runs[cell] = stands;
            else runs.Remove(cell);
        }
    }

    /// <summary>Every cell a part of this enclosure writes.</summary>
    internal IEnumerable<Column> Touched =>
        Roofed.Concat(Void).Concat(Entries.SelectMany(entry => entry.Flight.Keys.Concat(entry.Place.Keys).Concat(entry.Cheeks.Keys)));

    private IEnumerable<(Column Cell, ((int Floor, int Top)? Above, (int Floor, int Top)? Under, (int Floor, int Top)? Face) Runs)> LaidBy(
        string part, IReadOnlyDictionary<Column, (int Floor, int Top)> above,
        IReadOnlyDictionary<Column, (int Floor, int Top)> under, IReadOnlyDictionary<Column, int> bottoms)
    {
        int Bottom(Column cell) => Math.Min(bottoms.GetValueOrDefault(cell, FloorY), FloorY);
        // What a column keeps over its roof's floor once the hall is cut under it: the ground that stood higher.
        (int Floor, int Top)? Over(Column cell) =>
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
                var (lips, passages) = (new Dictionary<Column, int>(), new Dictionary<Column, int>());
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
}
