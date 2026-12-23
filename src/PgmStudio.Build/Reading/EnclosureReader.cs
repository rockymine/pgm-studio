using PgmStudio.Build.Lay;
using PgmStudio.Build.Sketch;
using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>Reads the enclosures the shapes of a sketch state.</summary>
public static class EnclosureReader
{
    /// <summary>Whether a shape states an enclosure the build reads.</summary>
    public static bool Is(SketchShape shape) => shape.Operation == ShapeOperations.Enclose && EnclosureFields.Read(shape) && Unread(shape) is null;

    /// <summary>What a shape states beside its checked <see cref="EnclosureFields"/> that no enclosure can have, or null.</summary>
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

    private static HashSet<Column> Outlined(IEnumerable<SketchShape> shapes, Func<SketchShape, double[][][]?> field) =>
        [.. shapes.SelectMany(shape => field(shape) ?? []).SelectMany(outline => Shape.Inside(outline))];

    private static (Frame Frame, Span Edge, string? Why) Opening(SketchShape shape, SketchEntry? entry, IReadOnlySet<Column> cells)
    {
        (Frame, Span, string?) Not(string why) => (default, default, why);
        var ring = shape.Vertices!;
        if (entry is null) return Not("that is not an object");
        if (entry.Edge < 0 || entry.Edge >= ring.Length)
            return Not($"on edge {entry.Edge}, and the outline has edges 0 to {ring.Length - 1}");
        if (entry.Place is { } place && entry.Rise is null)
            return Not($"with a `place` of {place} and no `rise`, and only a flight has a flat entry plate");
        if (entry.Cheeks is { } stated && entry.Rise is not > 1)
            return Not($"with `cheeks: {stated}` and no flight climbing more than a block, and only such a flight has cheeks");
        if (entry.CheekHeight is { } height && entry.Cheeks != Enclosure.LevelCheeks)
            return Not($"with a `cheek_height` of {height} and no `cheeks: {Enclosure.LevelCheeks}`, and only a level cheek has a height");
        var (from, to) = (ring[entry.Edge], ring[(entry.Edge + 1) % ring.Length]);
        var alongX = Math.Abs(from[1] - to[1]) < 1e-9;
        if (!alongX && Math.Abs(from[0] - to[0]) >= 1e-9)
            return Not($"on edge {entry.Edge}, which runs along neither x nor z");

        var (x, z) = (Span.Between(from[0], to[0]), Span.Between(from[1], to[1]));
        var after = alongX ? new ColumnRect(x.Min, z.Min, x.Max, z.Min + 1) : new ColumnRect(x.Min, z.Min, x.Min + 1, z.Max);
        var before = alongX ? after.Shifted(0, -1) : after.Shifted(-1, 0);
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
    }

    /// <summary>The enclosures the shapes of one layer state, in document order of their first shape.
    /// <paramref name="shapes"/> are the layer's shapes that state an enclosure the build reads
    /// (<see cref="Is"/>), each with the cells of its floor and their tops in the layer's own y, and
    /// <paramref name="baseY"/> the layer's. <paramref name="rooms"/> are the wool rooms standing on a hall's floor,
    /// each with the cells of its region and the clearance its shell takes: a room whose region meets an enclosure's
    /// floor is a part of it, floored level with the floor it meets, under a roof of its own over its shell, and with
    /// no void within the void's width of it.</summary>
    public static List<Enclosure> Of(string layer, int baseY,
                                      IReadOnlyList<(SketchShape Shape, IReadOnlyDictionary<Column, int> Tops)> shapes,
                                      IReadOnlyList<(IReadOnlyCollection<Column> Cells, int Clearance)>? rooms = null)
    {
        var placed = new HashSet<int>();
        var enclosures = new List<Enclosure>();
        foreach (var members in Columns.Groups([.. shapes.Select(shape => Columns.Of(shape.Tops.Keys))]))
        {
            var own = members.Select(at => shapes[at]).ToList();
            var floor = new Dictionary<Column, int>();
            foreach (var (_, tops) in own)
                foreach (var (cell, top) in tops) floor[cell] = top + baseY;

            var hall = floor.Keys.ToHashSet();
            var joined = new List<(HashSet<Column> Cells, int Clearance)>();
            for (var at = 0; at < (rooms?.Count ?? 0); at++)
            {
                var room = rooms![at];
                var meets = room.Cells.SelectMany(cell => cell.Beside().Prepend(cell)).Where(hall.Contains).ToList();
                if (meets.Count == 0 || !placed.Add(at)) continue;
                var level = meets.Max(cell => floor[cell]);
                foreach (var cell in room.Cells) floor.TryAdd(cell, level);
                joined.Add((room.Cells.ToHashSet(), room.Clearance));
            }

            // No void lies past the line of an edge an entry opens on, along that edge and the void's width
            // to either end of it, nor where a shape holds it back; an added void and an opening are void all
            // the same.
            var entries = new List<(SketchShape Shape, SketchEntry Entry, Frame Frame)>();
            var kept = new HashSet<Column>();
            foreach (var (shape, tops) in own)
                foreach (var entry in shape.Entries ?? [])
                {
                    // A hole the layer cuts across an entry's face leaves it opening on no floor, and it is not laid.
                    var (frame, edge, why) = Opening(shape, entry, tops.Keys.ToHashSet());
                    if (why is not null) continue;
                    entries.Add((shape, entry, frame));
                    foreach (var cell in Columns.Of(frame.ToMap(new ColumnRect(edge.Min - EnclosureLimits.Void.Lowest, 0, edge.Max + EnclosureLimits.Void.Lowest, EnclosureLimits.Void.Lowest)))) kept.Add(cell);
                }
            var stating = own.Select(member => member.Shape).ToList();
            var openings = stating.SelectMany(shape => shape.Openings ?? [])
                .Select(outline => Shape.Inside(outline).Where(cell => !floor.ContainsKey(cell)).ToHashSet())
                .Where(cells => cells.Count > 0).ToList();
            var hollow = Grown(floor.Keys, EnclosureLimits.Void.Lowest).Where(cell => !floor.ContainsKey(cell) && !kept.Contains(cell)).ToHashSet();
            foreach (var (cells, _) in joined) hollow.ExceptWith(Grown(cells, EnclosureLimits.Void.Lowest));
            hollow.ExceptWith(Outlined(stating, shape => shape.NoVoid));
            hollow.UnionWith(Outlined(stating, shape => shape.AddedVoid).Concat(openings.SelectMany(cells => cells))
                .Where(cell => !floor.ContainsKey(cell)));

            // A passage runs from the entry's face through the surround's width. The fill and the bedrock are
            // measured round it as round the floor, so its sides are lined, and they end at its outer end.
            // Shapes stating no clearance, or one of 13 or more, share the enclosure's roof; a shape stating less
            // stands under a lower roof of its own, over its own floor.
            static bool Lower(SketchShape shape) => shape.Clearance < EnclosureLimits.Clearance.Lowest;
            var shared = own.Where(member => !Lower(member.Shape)).ToList();
            int OwnTop((SketchShape Shape, IReadOnlyDictionary<Column, int> Tops) member) => member.Tops.Values.Max() + baseY;
            var roofY = shared.Count > 0
                ? shared.Max(OwnTop) + shared.Max(member => member.Shape.Clearance ?? EnclosureLimits.Clearance.Lowest)
                : own.Max(member => OwnTop(member) + member.Shape.Clearance!.Value);
            var lowerRoofs = new Dictionary<Column, int>();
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
            var wall = EnclosureLimits.Fill.Lowest + EnclosureLimits.Bedrock.Lowest;
            var derived = new List<EnclosureEntry>();
            var beyond = new HashSet<Column>();
            var open = new HashSet<Column>();
            foreach (var (shape, entry, frame) in entries)
            {
                var width = entry.Width;
                Column At(int along, int past) => frame.ToMap(new Column(along, past));
                bool Hollow(int along, int past) => hollow.Contains(At(along, past));

                var passage = new Dictionary<Column, int>();
                for (var along = 0; along < width; along++)
                    for (var past = 0; past < wall && !floor.ContainsKey(At(along, past)) && !Hollow(along, past); past++)
                        passage[At(along, past)] = floor[At(along, -1)];

                // The lip spans the passage's rows from wall to wall: the passage and the void either side of it.
                // The surround ends past it, and the void past its rows is open to the sky.
                var lip = new HashSet<Column>(passage.Keys);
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
                var outside = new ColumnRect(across.Min, wall, across.Max, int.MaxValue);
                open.UnionWith(hollow.Where(cell => outside.Contains(frame.ToLocal(cell))));

                // The flight's treads run out from the face, each a block from the last; the flat entry plate lies
                // past the last at its height; a cheek wall stands either side of the treads past the surround,
                // on the far side of any void beside them, in the form the entry states.
                var rise = entry.Rise ?? 0;
                var length = EnclosureLimits.Tread.Lowest * Math.Abs(rise);
                var foot = Math.Max(length, wall);
                var (flight, place, cheeks) = (new Dictionary<Column, int>(), new Dictionary<Column, int>(), new Dictionary<Column, int>());
                for (var along = 0; rise != 0 && along < width; along++)
                {
                    var level = floor[At(along, -1)];
                    for (var past = 0; past < foot; past++)
                        flight[At(along, past)] = level + Math.Sign(rise) * Math.Min(Math.Abs(rise), (past + 1) / EnclosureLimits.Tread.Lowest);
                    for (var past = foot; past < foot + (entry.Place ?? EnclosureLimits.Plate.Lowest); past++) place[At(along, past)] = level + rise;
                }
                var form = entry.Cheeks ?? Enclosure.AngledCheeks;
                if (rise > 0 && length > wall && form != Enclosure.NoCheeks)
                {
                    var over = shapeRoof[shape.Id] + 1 + own.Max(member => member.Shape.Cover ?? EnclosureLimits.Cover.Highest);
                    foreach (var (beside, away) in new[] { (0, -1), (width - 1, 1) })
                    {
                        var head = floor[At(beside, -1)] + rise - 1;
                        var anchor = Math.Max(over + wall, head + length) - 1;
                        for (var past = wall; form == Enclosure.LevelCheeks ? past < length : anchor - past >= head; past++)
                        {
                            var course = form == Enclosure.LevelCheeks ? (entry.CheekHeight is { } height ? head + height : over - 1) : anchor - past;
                            var clear = beside + away;
                            while (Hollow(clear, past)) clear += away;
                            for (var thick = 0; thick < EnclosureLimits.Cheek.Lowest; thick++) cheeks[At(clear + away * thick, past)] = course + 1;
                        }
                    }
                }
                derived.Add(new EnclosureEntry(shape.Id, entry.Edge, frame, width, passage, shapeRoof[shape.Id] - (entry.Lip ?? EnclosureLimits.Lip.Highest),
                                               rise, flight, place, cheeks, lip));
            }

            var passages = derived.SelectMany(entry => entry.Passage.Keys).ToList();
            var inside = floor.Keys.Concat(hollow.Where(cell => !open.Contains(cell))).Concat(passages).ToHashSet();
            var lined = Grown(inside, EnclosureLimits.Fill.Lowest);
            var cut = beyond.Concat(hollow).Concat(Unlined(inside, openings, wall)).ToHashSet();
            var fill = lined.Where(cell => !inside.Contains(cell) && !cut.Contains(cell)).ToHashSet();
            var bedrock = Grown(inside, wall).Where(cell => !lined.Contains(cell) && !cut.Contains(cell)).ToHashSet();
            var cores = Outlined(stating, shape => shape.Cores).Where(cell => !inside.Contains(cell) && !hollow.Contains(cell)).ToList();
            bedrock.UnionWith(cores);
            fill.ExceptWith(cores);

            // A tread, a flat entry plate or a cheek wall lies outside the surround: under the roof only the passage
            // carries treads.
            var roofed = inside.Concat(fill).Concat(bedrock).ToHashSet();
            Dictionary<Column, int> Outside(IReadOnlyDictionary<Column, int> cells, IReadOnlyDictionary<Column, int> keep) =>
                cells.Where(cell => keep.ContainsKey(cell.Key) || !roofed.Contains(cell.Key)).ToDictionary(cell => cell.Key, cell => cell.Value);
            var none = new Dictionary<Column, int>();
            derived = [.. derived.Select(entry => entry with
            {
                Flight = Outside(entry.Flight, entry.Passage), Place = Outside(entry.Place, none), Cheeks = Outside(entry.Cheeks, none),
            })];

            enclosures.Add(new Enclosure(
                own[0].Shape.Id, layer, [.. own.Select(member => member.Shape.Id)],
                baseY + (int)Math.Round(own.Min(member => Math.Max(0, member.Shape.Floor ?? 0))), roofY,
                own.Max(member => member.Shape.Cover ?? EnclosureLimits.Cover.Highest), floor, hollow, open, fill, bedrock, derived,
                own.Select(member => member.Shape.Through).FirstOrDefault(through => through is not null), lowerRoofs));
        }
        return enclosures;
    }

    private static IEnumerable<Column> Unlined(IReadOnlySet<Column> inside, IReadOnlyList<HashSet<Column>> openings, int wall)
    {
        var rest = inside.Where(cell => !openings.Any(opening => opening.Contains(cell))).ToHashSet();
        foreach (var opening in openings)
        {
            var most = ColumnRect.Around(opening).LongSide;
            var nearest = opening.Select(cell => (Cell: cell, Beside: cell.NearestWithin(most, rest.Contains))).ToList();
            if (nearest.Any(at => at.Beside is null)) continue;
            var reach = Math.Max(nearest.Max(at => at.Cell.StepsTo(at.Beside!.Value)), wall);
            foreach (var cell in Grown(opening, wall))
                if (cell.NearestWithin(reach, rest.Contains) is null) yield return cell;
        }
    }

    private static Columns Grown(IEnumerable<Column> cells, int by) => Columns.Of(cells).Grown(by, Neighbours.Eight);
}
