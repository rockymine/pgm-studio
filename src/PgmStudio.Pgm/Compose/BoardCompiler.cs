using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Pgm.Sketch;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Pgm.Compose;

/// <summary>
/// The composer's last stage: compiles a <see cref="ComposedBoard"/> one way into a <see cref="SketchLayout"/>
/// (land-connected pieces unioned into rectilinear shapes in the one mirrored group) and a <see cref="MapIntent"/>
/// (teams, spawns, wools, build and structures fanned from the team-0 unit by symmetry). Pure and
/// deterministic. What the compiled board breaks is asked of the sketch (<see cref="SketchPlayCheck"/>).
/// </summary>
internal static class BoardCompiler
{
    // Team slot palette, in orbit order (2 teams → red/blue, 4 → red/blue/yellow/green).
    private static readonly (string Id, string Name, string Color)[] Palette =
        [("red", "Red", "red"), ("blue", "Blue", "blue"), ("yellow", "Yellow", "yellow"), ("green", "Green", "green")];

    /// <summary>The layout and intent <paramref name="plan"/> compiles to. A piece fuses with the abutting pieces
    /// of its component at its surface; <paramref name="shapeOf"/>, where given, names the shape each piece joins
    /// instead, so pieces fuse only with the pieces it names alike and the shape takes that name as its anchor —
    /// how a composed board keeps its hub, its front line and each approach as shapes of their own. A piece it
    /// names nothing for fuses by its component as without it.</summary>
    public static (SketchLayout Layout, MapIntent Intent) Compile(ComposedBoard plan, Func<string, string?>? shapeOf = null)
    {
        // Declare the board's negative space before reading it, so a compound's enclosed void is a buffer piece
        // (BoardVoids).
        var declared = BoardVoids.Declare(plan);
        var d = ContactGraph.Build(declared);
        var layout = BuildLayout(declared, d, shapeOf);
        var intent = BuildIntent(declared, d, layout);
        return (layout, intent);
    }

    /// <summary>What the layout states about the ground under one orbit image of a room the plan placed: the
    /// plan's surface, level with the ground through its doors as they stand on that image. Every image states
    /// it, so the modifiers leave each image's ground alone the way they leave the authored room's.</summary>
    private static RoomGround AuthoredRoom(int surface, IEnumerable<Side> doors) => new()
    {
        Height = surface,
        Doors = [.. doors.Distinct().Select(SideWords.Word)],
    };

    // ── layout: unioned shapes + mirror islands + framing ───────────────────────────────────────────────

    /// <summary>What a compiled terrain shape answers to: the component it belongs to, named by its
    /// ordinally first piece, and the surface it stands at — <c>bahnhof-30</c>. A surface whose pieces fall
    /// into several disjoint patches numbers the ones after the first.
    ///
    /// <para>Derived from the plan's own names rather than from the emission order, because the id is an
    /// <b>address</b>: a theme, a relief scope and a bend are all keyed on it, and a positional id makes
    /// every one of them name a different shape the moment a piece is inserted anywhere earlier. A piece
    /// belongs to exactly one component, so the anchor is unique; ordinal rather than declared order, so
    /// moving a piece up the file does not rename what it anchors.</para></summary>
    private static string TerrainShapeId(string anchor, int surface, int ring) =>
        ring == 0 ? $"{anchor}-{surface}" : $"{anchor}-{surface}-{ring + 1}";

    /// <summary>What a buffer's subtract answers to — <c>channel-cut</c>, and numbered past the first where
    /// the buffer breaks into several rings around the terrain it is clipped to.</summary>
    private static string CutShapeId(string buffer, int ring) =>
        ring == 0 ? $"{buffer}-cut" : $"{buffer}-cut-{ring + 1}";

    private static SketchLayout BuildLayout(ComposedBoard plan, ContactGraph d, Func<string, string?>? shapeOf)
    {
        var shapes = new List<SketchShape>();
        var islandShapes = new List<string>();

        foreach (var component in d.Components)
        {
            var pieces = component.Select(id => d.Piece(id)!.Value).ToList();
            var anchor = component.OrderBy(id => id, StringComparer.Ordinal).First();
            // one shape per distinct surface within the component (a stepped island → stacked plateaus), or per
            // surface and named shape where the caller names them; a group whose pieces fall into several
            // disjoint patches (connected only through pieces of another group) emits one shape per patch, so
            // no patch is dropped.
            foreach (var group in pieces.GroupBy(p => (p.Surface, Shape: shapeOf?.Invoke(p.Id) ?? anchor))
                         .OrderBy(g => g.Key.Surface).ThenBy(g => g.Key.Shape, StringComparer.Ordinal))
            {
                var rects = group.Select(p => (p.Rect.MinX, p.Rect.MinZ, p.Rect.MaxX, p.Rect.MaxZ)).ToList();
                var patch = 0;
                foreach (var ring in RectilinearUnion.Outlines(rects))
                {
                    var id = TerrainShapeId(group.Key.Shape, group.Key.Surface, patch++);
                    shapes.Add(new SketchShape
                    {
                        Id = id,
                        Type = "polygon",
                        Operation = "add",
                        Height = group.Key.Surface,
                        Vertices = [.. ring],
                    });
                    islandShapes.Add(id);
                }
            }
        }

        // Buffers state the negative space (BoardVoids): each becomes a subtract shape, so the ground a compound
        // encircles stays void instead of taking the fill its outline implies. A buffer never takes terrain
        // away from a piece: it is clipped to what no generating piece covers.
        var terrain = d.Pieces.Select(p => (p.Rect.MinX, p.Rect.MinZ, p.Rect.MaxX, p.Rect.MaxZ)).ToList();
        foreach (var buffer in plan.Pieces.Where(p => p.Role == PieceRoles.Buffer))
        {
            var rect = ContactGraph.ToBlock(buffer.Rect, d.Cell);
            var patch = 0;
            foreach (var ring in RectilinearUnion.Difference([(rect.MinX, rect.MinZ, rect.MaxX, rect.MaxZ)], terrain))
            {
                var id = CutShapeId(buffer.Id, patch++);
                shapes.Add(new SketchShape
                {
                    Id = id,
                    Type = "polygon",
                    Operation = "subtract",
                    Vertices = [.. ring],
                });
                islandShapes.Add(id);
            }
        }

        // every shape is the team unit's, so the layout holds one mirrored group
        var islands = islandShapes.Count == 0 ? new List<SketchGroup>() :
        [
            new SketchGroup { Id = "team", Name = "Team island", Mirrors = true, ShapeIds = islandShapes },
        ];

        return new SketchLayout
        {
            Setup = new SketchSetup
            {
                MirrorMode = d.Mode,
                Center = new SketchCenter { Cx = 0, Cz = 0 },
                Bbox = FannedBbox(shapes, d),
            },
            Layers = [SketchLayer.Ground(shapes, islands)],
        };
    }

    // The framing box: the extent of every terrain shape's vertices fanned across the orbit, expanded one cell
    // all round. Negative space does not frame the board — a buffer out in the void states a reserved gap, and
    // sizing the view to it would frame ground that is not there.
    private static SketchBbox FannedBbox(List<SketchShape> shapes, ContactGraph d)
    {
        double minX = double.MaxValue, minZ = double.MaxValue, maxX = double.MinValue, maxZ = double.MinValue;
        foreach (var s in shapes.Where(s => s.Operation != "subtract"))
            foreach (var v in s.Vertices ?? [])
                for (var k = 0; k < d.Order; k++)
                {
                    var (x, z) = d.FanPoint(v[0], v[1], k);
                    minX = Math.Min(minX, x); minZ = Math.Min(minZ, z);
                    maxX = Math.Max(maxX, x); maxZ = Math.Max(maxZ, z);
                }
        if (minX > maxX) (minX, minZ, maxX, maxZ) = (0, 0, 0, 0);
        return new SketchBbox
        {
            MinX = minX - d.Cell, MinZ = minZ - d.Cell,
            MaxX = maxX + d.Cell, MaxZ = maxZ + d.Cell,
        };
    }

    // ── intent: teams/spawns/wools/build fanned from team 0 ─────────────────────────────────────────────

    private static MapIntent BuildIntent(ComposedBoard plan, ContactGraph d, SketchLayout layout)
    {
        var order = d.Order;
        var teams = Palette.Take(Math.Max(1, order))
            .Select(s => new TeamDef { Id = s.Id, Name = s.Name, Color = s.Color }).ToList();

        // The rooms the layout states a ground for, by their index in the lists below, keyed by the ids the
        // pieces are given once every list is built.
        var spawnRooms = new Dictionary<int, RoomGround>();
        var woolRooms = new Dictionary<int, RoomGround>();

        var spawns = new List<SpawnIntent>();
        for (var k = 0; k < order; k++)
            for (var spawnIndex = 0; spawnIndex < plan.Spawns.Count; spawnIndex++)
            {
                var s = plan.Spawns[spawnIndex];
                var piece = d.Piece(s.Piece);
                if (piece is null) continue;
                var (bx, bz) = BoardMarkers.Block(piece.Value.Rect, s.At);
                var (fx, fz) = BoardFacing(d, piece.Value, SpawnFacings.Direction(s.Facing));
                var doors = PieceDoors.ForSpawn(d, s.Piece, s.Facing);
                var (px, pz) = d.FanPoint(bx, bz, k);
                var prot = d.FanRect(piece.Value.Rect, k);
                spawns.Add(new SpawnIntent
                {
                    Team = teams[k].Id,
                    Stamp = Stamp(ThingKinds.Spawn, s.Id, spawnIndex, k),
                    Reflected = Symmetry.Reflects(d.Mode, k),
                    // Y here is the plan's own flat nominal height, exactly as ResolveGoalAnchor's is:
                    // informational, carried for a caller with no built world to read yet, and never the
                    // spawn's real Y. WorldBuilder resolves that against the terrain the modifiers
                    // actually left — FrameFloor over the room's own footprint, and the exported point is the
                    // pad it puts the player on (WX5). Reading this number as the answer would be a bug;
                    // it is not read, and SpawnAndWoolAnchorTests holds that.
                    Point = new Pt(px, piece.Value.Surface, pz),
                    // The whole spawn piece: the anti-grief zone, and the ground the room is framed on.
                    Protection = [new PgmRectangle(prot.MinX, prot.MinZ, prot.MaxX, prot.MaxZ)],
                    Yaw = FanYaw(d, bx, bz, fx, fz, k),
                    // A spawn's door is centred on its wall, and the wall is fanned the way the yaw beside it is:
                    // the region, the footprint and the iron all turn with the orbit, so a side stated in the
                    // authored unit's frame is the wrong side on every image but the first. The stamper reads
                    // the doors as they stand, so this is where the turn has to happen.
                    Doors = [.. FanDoors(d, doors, bx, bz, k).Select(StatedDoor.Centred)],
                });
                if (piece.Value.Role == PieceRoles.Spawn)
                    spawnRooms[spawns.Count - 1] = AuthoredRoom(piece.Value.Surface, FanDoors(d, doors, bx, bz, k));
            }

        // wools: team-outer, placement-inner (matches the intent's grouping); auto colour with a global dye cursor
        var wools = new List<WoolIntent>();
        var dyeCursor = 0;
        for (var k = 0; k < order; k++)
            for (var i = 0; i < plan.Wools.Count; i++)
            {
                var w = plan.Wools[i];
                var piece = d.Piece(w.Piece);
                if (piece is null) continue;
                var (bx, bz) = BoardMarkers.Block(piece.Value.Rect, w.At);
                var (px, pz) = d.FanPoint(bx, bz, k);
                var color = i == 0 ? teams[k].Color
                    : PieceDefaults.Dyes[dyeCursor++ % PieceDefaults.Dyes.Length];
                var room = d.FanRect(piece.Value.Rect, k);
                // A wool-room ROLE piece opens a door at each entry interface (WX6); a wool on a plain piece
                // states none, and a cage with no door takes one on the side its build finds the most ground.
                var isRoomPiece = piece.Value.Role == PieceRoles.WoolRoom;
                wools.Add(new WoolIntent
                {
                    Owner = teams[k].Id,
                    Stamp = Stamp(ThingKinds.WoolRoom, w.Id, i, k),
                    Reflected = Symmetry.Reflects(d.Mode, k),
                    Color = color,
                    // The whole wool-room piece: the room region, and the ground the cage is framed on.
                    Protection = [new PgmRectangle(room.MinX, room.MinZ, room.MaxX, room.MaxZ)],
                    Doors = isRoomPiece
                        ? [.. WoolEntrySegments(d, w.Piece).SelectMany(seg => EntryDoor(d, piece.Value.Rect, seg, k))]
                        : [],
                    // Nominal, like the spawn's above and the goal anchor's below: the wool's real Y is the
                    // course its cage puts it on, over the ground WorldBuilder measured.
                    Spawn = new Pt(px, piece.Value.Surface, pz),
                });
                if (isRoomPiece)
                    woolRooms[wools.Count - 1] = AuthoredRoom(piece.Value.Surface,
                        FanDoors(d, PieceDoors.ForWoolRoom(d, w.Piece, piece.Value.Rect), bx, bz, k));
            }

        // No MaxHeight: the ceiling is measured off the terrain the world build produces, not asserted from
        // plan space, so this leaves it unset for WorldBuilder to fill (BuildCeiling).
        var build = new BuildIntent
        {
            Areas = FanRects(plan.Zones.Select(z => z.Rect), d).ConvertAll<PieceArea>(rect => rect),
            Holes = [],
        };

        // A nominal height over the nominal ground: the plan states neither the terrain that will roll under
        // the centre nor anything drawn over it, so this is a starting point rather than an answer. The
        // export seats the stand clear of what the world actually builds there and writes the height it
        // settled on back into the intent (EX5).
        var observerY = plan.Surface + 15;

        var structures = BuildStructures(d);

        var intent = PlayIds.Assign(new MapIntent
        {
            Teams = teams,
            MaxPlayers = plan.MaxPlayers,
            Spawns = spawns,
            Wools = wools,
            Observer = new ObserverIntent { Point = new Pt(0, observerY, 0), Yaw = 0 },
            Build = build,
            Meta = new MetaIntent
            {
                Name = plan.Name,
            },
            Structures = structures.IsEmpty ? null : structures,
        });

        var rooms = spawnRooms.Select(room => (Id: intent.Spawns[room.Key].Id, Ground: room.Value))
            .Concat(woolRooms.Select(room => (Id: intent.Wools![room.Key].Id, Ground: room.Value)))
            .ToDictionary(room => room.Id, room => room.Ground);
        if (rooms.Count > 0) layout.Rooms = rooms;
        return intent;
    }

    // ── structures: entrance redstone and approach walls ────────────────────────────────────────────────
    //
    // Directives are computed once on the authored team-0 unit, then fanned to every orbit image in absolute
    // block coordinates (the world-export path stamps them verbatim). Fanning is deduplicated so a
    // self-symmetric directive lands once.
    private static StructureIntent BuildStructures(ContactGraph d)
    {
        var s = new StructureIntent();

        // ST1 entrance redstone — the last block row inside the room along each entry interface: every
        // terrain↔wool-room land seam, and every build-zone frontline edge on a room piece (WX6 — bridging
        // in through the build region is an entrance like any seam). A land seam is what
        // ContactGraph.IsLandInterface calls one, which is full-width or narrow: an interface under the
        // band's corridor width is still the way into the room, and the segment's own WoolRoom flag is
        // raised through that same predicate.
        var lineSeen = new HashSet<(int, int, int, int)>();
        var entranceSegments = new List<(ColumnRect Room, int X1, int Z1, int X2, int Z2)>();
        foreach (var seg in d.InterfaceSegments.Where(g => g.WoolRoom && ContactGraph.IsLandInterface(g.Kind)))
        {
            var a = d.Piece(seg.A)!.Value;
            var b = d.Piece(seg.B)!.Value;
            var room = a.Role == PieceRoles.WoolRoom ? a : b;
            entranceSegments.Add((room.Rect, seg.X1, seg.Z1, seg.X2, seg.Z2));
        }
        foreach (var edge in d.FrontlineEdges)
        {
            var piece = d.Piece(edge.Piece);
            if (piece?.Role == PieceRoles.WoolRoom)
                entranceSegments.Add((piece.Value.Rect, edge.X1, edge.Z1, edge.X2, edge.Z2));
        }
        for (var entrance = 0; entrance < entranceSegments.Count; entrance++)
        {
            var (roomRect, sx1, sz1, sx2, sz2) = entranceSegments[entrance];
            var (ex1, ez1, ex2, ez2) = EntranceRow(roomRect, sx1, sz1, sx2, sz2);
            // Fan the row as a block-region rect, not as its two endpoints: a block at index c occupies
            // [c, c+1), so it mirrors to block −c−1, not −c. Reflecting the endpoint points lands a mirror
            // image one block off — inset into the room, or past its edge into the void. FanRect re-bounds
            // the fanned corners, carrying the block interval across; the inclusive ends come back as
            // (min, max−1) per axis.
            var row = new ColumnRect(
                (int)Math.Min(ex1, ex2), (int)Math.Min(ez1, ez2),
                (int)Math.Max(ex1, ex2) + 1, (int)Math.Max(ez1, ez2) + 1);
            for (var k = 0; k < d.Order; k++)
            {
                var r = d.FanRect(row, k);
                int x1 = r.MinX, z1 = r.MinZ, x2 = r.MaxX - 1, z2 = r.MaxZ - 1;
                if (lineSeen.Add((x1, z1, x2, z2)) && lineSeen.Add((x2, z2, x1, z1)))
                    s.RedstoneLines.Add(new RedstoneLine(x1, z1, x2, z2,
                        new StampId(ThingKinds.RedstoneLine, entrance.ToString(System.Globalization.CultureInfo.InvariantCulture), k)));
            }
        }

        // ST4 approach walls — a bedrock barrier over each marked wool-lane interface, on the attack side.
        var wallSeen = new HashSet<(int, int, int, int)>();
        var wallInterfaces = d.WallInterfaces.ToList();
        for (var wallIndex = 0; wallIndex < wallInterfaces.Count; wallIndex++)
        {
            var c = wallInterfaces[wallIndex];
            var (approach, _) = d.ApproachSide(c);
            var pieceA = d.Piece(c.A)!.Value;
            var pieceB = d.Piece(c.B)!.Value;
            var (minX, minZ, maxX, maxZ) = ContactGraph.WallFootprint(pieceA, pieceB);
            // The plan tier's answer, from the surface the approach was drawn at. It is what the plan
            // preview draws and what the stamper falls back to where the solved surface has nothing to say
            // about a column; the built wall takes its height from the ground as built instead,
            // because a piece's stated surface does not move when a modifier lifts the seam.
            var topY = approach.Surface + RoomFrames.WallCourses - 1;
            // The chest opens on the approach — the same side the wall takes its height from, and the side
            // both teams reach the line across. Carried as a piece rather than a face so it survives the
            // orbit: a reflection swaps which of the two faces has the smaller coordinate.
            var chestRect = approach.Rect;
            var unit = wallIndex.ToString(System.Globalization.CultureInfo.InvariantCulture);
            for (var k = 0; k < d.Order; k++)
            {
                var r = d.FanRect(new ColumnRect(minX, minZ, maxX, maxZ), k);
                if (!wallSeen.Add((r.MinX, r.MinZ, r.MaxX, r.MaxZ))) continue;
                var face = d.FanRect(chestRect, k);
                var thinAlongX = r.MaxX - r.MinX <= r.MaxZ - r.MinZ;
                var onMinFace = thinAlongX ? face.MaxX <= r.MinX + 1 : face.MaxZ <= r.MinZ + 1;
                var image = k;
                var (wall, chests) = ApproachWalls.OverSeam(new ColumnRect(r.MinX, r.MinZ, r.MaxX, r.MaxZ), topY, onMinFace,
                    new StampId(ThingKinds.Wall, unit, k), chest => new StampId(ThingKinds.Chest, $"{unit}-{chest}", image));
                s.Walls.Add(wall);
                s.Chests.AddRange(chests);
            }
        }

        return s;
    }

    // The redstone row: one block inside the wool room, running the entry-interface width, with the two
    // endpoints (where the torches sit). The segment lies on the room piece's boundary — a piece↔piece
    // border or a build-zone frontline edge — and the room's side of it picks the row.
    private static (double X1, double Z1, double X2, double Z2) EntranceRow(
        ColumnRect room, int x1, int z1, int x2, int z2)
    {
        if (x1 == x2)   // vertical seam at x = seam; room lies to one side
        {
            int seamX = x1;
            int col = room.MinX == seamX ? seamX : seamX - 1;   // first room block column
            int loZ = Math.Min(z1, z2), hiZ = Math.Max(z1, z2);
            return (col, loZ, col, hiZ - 1);
        }
        else            // horizontal seam at z = seam
        {
            int seamZ = z1;
            int row = room.MinZ == seamZ ? seamZ : seamZ - 1;
            int loX = Math.Min(x1, x2), hiX = Math.Max(x1, x2);
            return (loX, row, hiX - 1, row);
        }
    }

    /// <summary>The entry interfaces of a wool-room piece (WX6), as degenerate block rects on its boundary
    /// (zero thickness across the seam): every terrain↔room land seam plus every build-zone frontline edge.
    /// The world exporter cuts the cage doors and lays the entrance redstone on exactly these; empty means
    /// the room is unreachable, which the validator refuses.</summary>
    internal static List<ColumnRect> WoolEntrySegments(ContactGraph d, string pieceId)
    {
        var segments = new List<ColumnRect>();
        foreach (var seg in d.InterfaceSegments)
            if (seg.WoolRoom && ContactGraph.IsLandInterface(seg.Kind)
                && (seg.A == pieceId || seg.B == pieceId))
                segments.Add(new ColumnRect(Math.Min(seg.X1, seg.X2), Math.Min(seg.Z1, seg.Z2),
                    Math.Max(seg.X1, seg.X2), Math.Max(seg.Z1, seg.Z2)));
        foreach (var edge in d.FrontlineEdges)
            if (edge.Piece == pieceId)
                segments.Add(new ColumnRect(Math.Min(edge.X1, edge.X2), Math.Min(edge.Z1, edge.Z2),
                    Math.Max(edge.X1, edge.X2), Math.Max(edge.Z1, edge.Z2)));
        return segments;
    }

    /// <summary>The door an entry segment of a wool room opens, on orbit image <paramref name="k"/>: centred on
    /// the segment, on the wall of <paramref name="room"/> it lies along; none for a segment on no edge.</summary>
    private static IEnumerable<StatedDoor> EntryDoor(ContactGraph d, ColumnRect room, ColumnRect seg, int k)
    {
        if (RoomFrames.EntryDoors([(seg.MinX, seg.MinZ, seg.MaxX, seg.MaxZ)], room) is not [var asked]) yield break;
        double x = (seg.MinX + seg.MaxX) / 2.0, z = (seg.MinZ + seg.MaxZ) / 2.0;
        var (fannedX, fannedZ) = d.FanPoint(x, z, k);
        foreach (var edge in FanDoors(d, [asked.Edge], x, z, k)) yield return StatedDoor.At(edge, fannedX, fannedZ);
    }

    // Fan a set of cell rects to every orbit image, de-duplicating exact repeats (self-symmetric rects).
    private static List<PgmRectangle> FanRects(IEnumerable<CellRect> cellRects, ContactGraph d)
    {
        var areas = new List<PgmRectangle>();
        var seen = new HashSet<(int, int, int, int)>();
        foreach (var cr in cellRects)
        {
            var block = ContactGraph.ToBlock(cr, d.Cell);
            for (var k = 0; k < d.Order; k++)
            {
                var r = d.FanRect(block, k);
                if (seen.Add((r.MinX, r.MinZ, r.MaxX, r.MaxZ)))
                    areas.Add(new PgmRectangle(r.MinX, r.MinZ, r.MaxX, r.MaxZ));
            }
        }
        return areas;
    }


    /// <summary>The identity a placement carries into the world: its own id where the author gave it one, its
    /// index in the authored list where they did not, and which orbit image this fan is producing. Minted here
    /// because here is where both halves are known — the stamper receives an already-fanned list and can only
    /// count, which is what made two images of one thing unpairable.</summary>
    private static StampId Stamp(string kind, string authoredId, int index, int image)
        => new(kind, string.IsNullOrEmpty(authoredId) ? index.ToString(System.Globalization.CultureInfo.InvariantCulture) : authoredId, image);

    // The direction a spawn's door actually opens: the authored facing, unless it points through a wall
    // that opens onto the void — a piece on the edge of the board whose door would be its only exit over
    // the drop. Resolved once on the authored (team-0) piece, in the piece's own local frame, so the result
    // fans through FanYaw exactly like the authored facing did; the rule is "face the board", not a fixed
    // compass point, and it therefore reflects and rotates correctly with every orbit image.
    //
    // A piece with no open side at all (an isolated island with no interface to anything) keeps the
    // authored facing — there is no safer wall to pick, and the marker still resolves to a door somewhere.
    private static (int Dx, int Dz) BoardFacing(ContactGraph d, DerivedPiece piece, (int Dx, int Dz) authored)
    {
        var open = PieceDoors.OpenSides(d, piece);
        if (open.Count == 0 || open.Keys.Any(side => side.Lean(authored) > 0)) return authored;

        // Nothing the player was aimed at opens, so aim them at what does: the open sides summed, which is
        // one wall where one opens and the corner between them where two do. Sides that open opposite each
        // other cancel and leave the authored word, since neither is more the board than the other.
        var (dx, dz) = (0, 0);
        foreach (var side in open.Keys)
        {
            var (ox, oz) = side.Outward();
            (dx, dz) = (dx + ox, dz + oz);
        }
        return (dx, dz) == (0, 0) ? authored : (Math.Sign(dx), Math.Sign(dz));
    }

    // The k-th orbit image's yaw: fan the facing as a direction (image of point+dir minus image of point).
    /// <summary>The walls a room opens through, turned onto orbit image <paramref name="k"/>. Read the way
    /// <see cref="FanYaw"/> reads a facing: fan the marker and the marker one step along the wall's outward
    /// normal, and the step between the two images names the wall that normal now points at. Order is kept,
    /// because <c>Doors[0]</c> is the wall a room's monument slots and its shed's rise are measured from.</summary>
    private static List<Side> FanDoors(
        ContactGraph d, IReadOnlyList<Side> doors, double x, double z, int k)
    {
        if (k == 0 || doors.Count == 0) return [.. doors];
        var origin = d.FanPoint(x, z, k);
        var turned = new List<Side>(doors.Count);
        foreach (var door in doors)
        {
            var (ox, oz) = door.Outward();
            var stepped = d.FanPoint(x + ox, z + oz, k);
            var step = ((int)Math.Round(stepped.X - origin.X), (int)Math.Round(stepped.Z - origin.Z));
            if (Sides.Nearest(step, Sides.All) is { } edge && !turned.Contains(edge)) turned.Add(edge);
        }
        return turned;
    }

    private static double FanYaw(ContactGraph d, double x, double z, int dx, int dz, int k)
    {
        var p = d.FanPoint(x, z, k);
        var q = d.FanPoint(x + dx, z + dz, k);
        var yaw = Math.Round(Math.Atan2(-(q.X - p.X), q.Z - p.Z) * 180 / Math.PI);
        return ((yaw % 360) + 360) % 360;
    }
}
