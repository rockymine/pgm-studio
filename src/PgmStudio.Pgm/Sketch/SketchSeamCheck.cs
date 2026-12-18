using PgmStudio.Minecraft.Movement;
using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Pgm.Derive;
using PgmStudio.Pgm.Boards;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Pgm.Sketch;

/// <summary>
/// The rules about where the intent's areas, lanes, walls and doors meet the ground the sketch builds
/// (<see cref="SketchGround"/>): a region narrower than a corridor (<c>G2</c>), a region or lane against a spawn
/// (<c>BZ5</c>), regions stitched into one rectangle (<c>BZ11</c>), a lane over ground (<c>BZ12</c>), a wall
/// against a wool's room (<c>PL13</c>) or with ground running past its end (<c>PL17</c>), the mouth a wall bars
/// (<c>ST8</c>) and a wall crowding the entrance it stands before (<c>ST11</c>), bare void near a spawn's
/// door (<c>SP9</c>), a step of two blocks or more at a spawn's door (<c>SP8</c>), at a wool room's entry
/// (<c>WL11</c>) or where two shapes meet (<c>EL1</c>), and a wool room's door opening onto no ground (<c>WL21</c>). Each is measured in blocks; a piece is asked
/// once, by its authored image. A spawn's door and a wool room's door are one measure: the way out is the side the
/// door faces plus the halves of both flanks toward it, each side judged alone, its step per owner of the ground
/// there is the smallest step no side walks, and the nearest bare void is searched out from the door's span. The
/// rules judge the two apart.
/// </summary>
public static class SketchSeamCheck
{
    /// <summary>How near bare void may come to a spawn's door, in blocks: void nearer than this is a fault.</summary>
    public const int DoorVoidBlocks = 4;

    /// <summary>The narrowest a lane, a build region or a water lane may be across, in blocks (G2).</summary>
    public const int CorridorMin = 10;

    /// <summary>What the intent's pieces break against the ground the layout builds; nothing where it builds
    /// no ground.</summary>
    public static Findings Check(string layoutJson, MapIntent intent, SymmetryFrame? board = null)
    {
        intent = WoolDoors.Settled(intent, layoutJson);
        if (SketchGround.Of(layoutJson, intent) is not { } ground) return Findings.None;
        var areas = SketchGround.AuthoredAreas(intent, board);
        var lanes = SketchGround.AuthoredLanes(intent, board);
        var findings = new List<Finding>();

        foreach (var (zone, what) in areas.Select(area => (area, "build region")).Concat(lanes.Select(lane => (lane, "water lane"))))
        {
            var across = RegionSpan.Blocks(zone.Bounds).ShortSide;
            if (across < CorridorMin)
                findings.Add(Complaint(LayoutRules.CorridorWidth,
                    $"{what} '{zone.Id}' is {across} blocks across its shorter side, less than {CorridorMin} blocks",
                    zone.Id));
            var spawns = intent.Spawns.Where(spawn => spawn.Protection.Any(region => ShapeRelation.Of(RegionSpan.Columns([region]), zone.Columns()).Joins))
                .Select(spawn => spawn.Id).ToList();
            if (spawns.Count > 0)
                findings.Add(Complaint(LayoutRules.ZoneTouchesSpawn,
                    $"{what} '{zone.Id}' touches the region of {(spawns.Count == 1 ? "spawn" : "spawns")} {Wording.Ids(spawns)}",
                    [zone.Id, .. spawns]));
        }

        foreach (var lane in lanes)
            foreach (var owner in lane.Cells().Where(ground.Filled.ContainsKey).Select(cell => ground.Filled[cell].Owner).Distinct())
                findings.Add(Complaint(LayoutRules.WaterLaneOverGround,
                    $"water lane '{lane.Id}' overlaps the ground of {Named(owner)}", Subjects(lane.Id, owner)));

        findings.AddRange(Stitched(areas));

        var tops = new Dictionary<(int X, int Z), int>();
        var byLayer = new Dictionary<string, Dictionary<(int X, int Z), int>>();
        foreach (var column in SketchRasterizer.RasterizeColumns(layoutJson))
        {
            if (!tops.TryGetValue((column.X, column.Z), out var top) || column.YTop > top) tops[(column.X, column.Z)] = column.YTop;
            if (!byLayer.TryGetValue(column.Layer, out var own)) byLayer[column.Layer] = own = [];
            if (!own.TryGetValue((column.X, column.Z), out var ownTop) || column.YTop > ownTop) own[(column.X, column.Z)] = column.YTop;
        }
        var halls = HallFloors(layoutJson);
        findings.AddRange(ShapeSteps(layoutJson, intent, byLayer));
        IReadOnlyDictionary<(int X, int Z), int> TopsOf(string? layer) =>
            layer is not { Length: > 0 } named ? tops
            : halls.TryGetValue(named, out var hall) ? hall
            : byLayer.TryGetValue(named, out var own) ? own : tops;
        var entries = (intent.Wools ?? []).SelectMany(wool => Entries(wool).Select(side => (Wool: wool.Id, Side: side)))
            .ToList();

        var woolRegions = (intent.Wools ?? []).SelectMany(wool => wool.Protection.Select(region => (wool.Id, Cells: Cells(region).ToHashSet())))
            .ToList();
        foreach (var wall in (intent.Structures?.Walls ?? []).Where(wall => Authored(wall.Stamp)))
        {
            var columns = wall.Cells().ToList();
            var against = woolRegions.FirstOrDefault(region => columns.Any(cell => region.Cells.Contains(cell) || Geom.Cells.N4(cell).Any(region.Cells.Contains)));
            if (against.Cells is not null)
            {
                findings.Add(new Finding(BoardRules.WallOnWoolRoom,
                    $"approach wall '{wall.Id}' touches the room region of wool '{against.Id}'", Subjects: [wall.Id, against.Id]));
                continue;
            }

            var line = new Line(wall);
            if (line.Length == 0) continue;
            if (line.Flank(ground) is { } flank)
                findings.Add(Complaint(BoardRules.WallAtJunction,
                    $"approach wall '{wall.Id}' has the ground of {Named(flank)} running past its end", Subjects(wall.Id, flank)));
            var mouth = line.Mouth(ground);
            if (mouth < ApproachWall.MouthMinBlocks || mouth > ApproachWall.MouthMaxBlocks)
                findings.Add(Complaint(LayoutRules.ApproachWallEdgeLength,
                    $"approach wall '{wall.Id}' bars a mouth {mouth} blocks across, "
                    + Wording.Beyond(mouth, ApproachWall.MouthMinBlocks, ApproachWall.MouthMaxBlocks), wall.Id));

            // The entrance it stands before: the nearest entry parallel to it and joined to it by unbroken ground
            // across the span they share; a wall barring a side approach defends a flank. Only the near half of
            // the seat is asked, since a wool takes a wall per approach and one farther out guards its own.
            var alongX = Math.Abs(wall.End.X - wall.Start.X) >= Math.Abs(wall.End.Z - wall.Start.Z);
            var defended = entries
                .Where(entry => entry.Side.Edge.AlongX() == alongX && Joined(wall, entry.Side, alongX, ground))
                .Select(entry => (entry.Wool, Gap: ApproachWall.Standoff(wall.Start.X, wall.Start.Z, wall.End.X, wall.End.Z,
                    entry.Side.X1, entry.Side.Z1, entry.Side.X2, entry.Side.Z2)))
                .OrderBy(entry => entry.Gap)
                .FirstOrDefault();
            if (defended.Wool is not null && defended.Gap < ApproachWall.StandoffMinBlocks)
                findings.Add(Complaint(LayoutRules.ApproachWallStandoff,
                    $"approach wall '{wall.Id}' stands {defended.Gap} blocks from the entrance of wool '{defended.Wool}', "
                    + $"less than {ApproachWall.StandoffMinBlocks} blocks", wall.Id, defended.Wool));
        }

        foreach (var spawn in intent.Spawns.Where(spawn => Authored(spawn.Stamp) && spawn.Protection.Count > 0))
            foreach (var door in spawn.AskedDoors())
            {
                foreach (var (owner, step) in DoorSteps(spawn.Protection, door, ground, tops))
                    findings.Add(Complaint(LayoutRules.SpawnExitStep,
                        $"spawn '{spawn.Id}' steps {step} blocks to the ground of {Named(owner)} ahead of its {door.Edge.Word()} door, "
                        + $"more than {Step.MaxWalk} block", new Measurement(step, High: Step.MaxWalk), Subjects(spawn.Id, owner)));
                if (VoidNear(spawn.Protection, door, ground) is { } near)
                    findings.Add(Complaint(LayoutRules.SpawnDoorGround,
                        $"spawn '{spawn.Id}' has bare void {near} blocks from its {door.Edge.Word()} door, nearer than {DoorVoidBlocks} blocks",
                        new Measurement(near, Low: DoorVoidBlocks), spawn.Id));
            }

        foreach (var wool in (intent.Wools ?? []).Where(wool => Authored(wool.Stamp) && wool.Protection.Count > 0))
            foreach (var door in StatedDoor.Asked(wool.Doors))
            {
                foreach (var (owner, step) in DoorSteps(wool.Protection, door, ground, TopsOf(wool.Layer)))
                    findings.Add(Complaint(LayoutRules.WoolEntryStep,
                        $"the room of wool '{wool.Id}' steps {step} blocks to the ground of {Named(owner)} at its {door.Edge.Word()} "
                        + $"entry, more than {Step.MaxWalk} block", new Measurement(step, High: Step.MaxWalk), Subjects(wool.Id, owner)));
                if (!OpensOnGround(wool.Protection, door, ground))
                    findings.Add(Complaint(LayoutRules.WoolDoorGround,
                        $"the room of wool '{wool.Id}' has its {door.Edge.Word()} door opening onto no ground", wool.Id));
            }
        return findings;
    }

    // Touching areas grouped, and a group of two or more whose cells fill the rectangle around them.
    private static IEnumerable<Finding> Stitched(IReadOnlyList<PieceArea> areas)
    {
        var group = Enumerable.Range(0, areas.Count).ToArray();
        int Root(int index) => group[index] == index ? index : group[index] = Root(group[index]);
        for (var i = 0; i < areas.Count; i++)
            for (var j = i + 1; j < areas.Count; j++)
                if (ShapeRelation.Of(areas[i].Columns(), areas[j].Columns()).Joins) group[Root(i)] = Root(j);

        foreach (var members in Enumerable.Range(0, areas.Count).GroupBy(Root).Select(g => g.Select(index => areas[index]).ToList()))
        {
            if (members.Count < 2) continue;
            var covered = members.SelectMany(area => area.Cells()).ToHashSet();
            var bounds = ColumnRect.Around(covered);
            if (covered.Count != (bounds.MaxX - bounds.MinX) * (bounds.MaxZ - bounds.MinZ)) continue;
            var ids = members.Select(area => area.Id).ToList();
            yield return Complaint(LayoutRules.StitchedZones,
                $"build regions {Wording.Ids(ids)} touch and together fill one rectangle", [.. ids]);
        }
    }

    /// <summary>One side of a room's region: the edge it faces, its line in block corners, and each block along it
    /// paired with the block just outside.</summary>
    private sealed record Wall(Side Edge, int X1, int Z1, int X2, int Z2, List<((int, int) Inside, (int, int) Outside)> Blocks);

    private static IEnumerable<Wall> Walls(IEnumerable<PgmRectangle> regions)
    {
        foreach (var region in regions)
        {
            var (minX, minZ, maxX, maxZ) = RegionSpan.Blocks(region);
            yield return new Wall(Side.North, minX, minZ, maxX, minZ,
                [.. Enumerable.Range(minX, maxX - minX).Select(x => ((x, minZ), (x, minZ - 1)))]);
            yield return new Wall(Side.South, minX, maxZ, maxX, maxZ,
                [.. Enumerable.Range(minX, maxX - minX).Select(x => ((x, maxZ - 1), (x, maxZ)))]);
            yield return new Wall(Side.West, minX, minZ, minX, maxZ,
                [.. Enumerable.Range(minZ, maxZ - minZ).Select(z => ((minX, z), (minX - 1, z)))]);
            yield return new Wall(Side.East, maxX, minZ, maxX, maxZ,
                [.. Enumerable.Range(minZ, maxZ - minZ).Select(z => ((maxX - 1, z), (maxX, z)))]);
        }
    }

    // Whether the wall and an entry overlap along their line and every block between them, across that overlap,
    // is ground.
    private static bool Joined(WallStructure wall, Wall side, bool alongX, BoardGround ground)
    {
        var (lo, hi) = alongX
            ? (Math.Max(Math.Min(wall.Start.X, wall.End.X), side.X1), Math.Min(Math.Max(wall.Start.X, wall.End.X), side.X2))
            : (Math.Max(Math.Min(wall.Start.Z, wall.End.Z), side.Z1), Math.Min(Math.Max(wall.Start.Z, wall.End.Z), side.Z2));
        if (hi <= lo) return false;
        var (from, to) = alongX ? (Math.Min(wall.Start.Z, side.Z1), Math.Max(wall.Start.Z, side.Z1)) : (Math.Min(wall.Start.X, side.X1), Math.Max(wall.Start.X, side.X1));
        for (var along = lo; along < hi; along++)
            for (var across = from; across < to; across++)
                if (!ground.Filled.ContainsKey(alongX ? (along, across) : (across, along))) return false;
        return true;
    }

    // What of a side lies ahead of a spawn's door: the door's own side whole, a flank side's blocks past the
    // middle of the region toward the door, and nothing of the back.
    private static Wall? Ahead(Wall side, Side door, IReadOnlyList<PgmRectangle> regions)
    {
        if (side.Edge == door) return side;
        if (side.Edge.AlongX() == door.AlongX()) return null;
        var (dirX, dirZ) = door.Outward();
        var middleX = regions.Average(region => (region.MinX + region.MaxX) / 2);
        var middleZ = regions.Average(region => (region.MinZ + region.MaxZ) / 2);
        var ahead = side.Blocks.Where(pair => (pair.Inside.Item1 + 0.5 - middleX) * dirX + (pair.Inside.Item2 + 0.5 - middleZ) * dirZ > 0)
            .ToList();
        return ahead.Count == 0 ? null : side with { Blocks = ahead };
    }

    // The sides of a wool's region its doors open through: a side of the region's bounds per edge a door faces.
    private static IEnumerable<Wall> Entries(WoolIntent wool)
    {
        if (wool.Protection.Count == 0) yield break;
        var edges = StatedDoor.Asked(wool.Doors).Select(door => door.Edge).ToHashSet();
        foreach (var side in Walls([PgmRectangle.Around(wool.Protection)]).Where(side => edges.Contains(side.Edge))) yield return side;
    }

    /// <summary>How far a door's span reaches either side of its centre, in blocks: three blocks where the centre is
    /// a block's middle, four where it falls between two blocks.</summary>
    private const double DoorHalfSpan = 1.5;

    // A room's way out through one door: the side the door faces whole, and the blocks of each flank side past the
    // middle of the room toward the door. The same edges for a spawn and a wool room.
    private static IEnumerable<Wall> DoorExit(IReadOnlyList<PgmRectangle> regions, Side door) =>
        Walls(regions).Select(side => Ahead(side, door, regions)).OfType<Wall>();

    // Each owner of the ground outside a room's way out through a door with a side it cannot walk, and the smallest
    // such step.
    private static IEnumerable<(string Owner, int Step)> DoorSteps(
        IReadOnlyList<PgmRectangle> regions, AskedDoor door, BoardGround ground, IReadOnlyDictionary<(int X, int Z), int> tops) =>
        DoorExit(regions, door.Edge).SelectMany(side => Steps(side, regions, ground, tops))
            .GroupBy(crossing => crossing.Owner)
            .Select(group => (group.Key, group.Min(crossing => crossing.Step)));

    // The blocks just outside a door: the side it faces, within DoorHalfSpan of its centre, stepped past the room's
    // own regions.
    private static IEnumerable<Column> DoorSpan(IReadOnlyList<PgmRectangle> regions, AskedDoor door)
    {
        var side = Walls([PgmRectangle.Around(regions)]).First(side => side.Edge == door.Edge);
        var alongX = side.Edge.AlongX();
        var centre = door.Along ?? (alongX ? (side.X1 + side.X2) / 2.0 : (side.Z1 + side.Z2) / 2.0);
        var (dirX, dirZ) = door.Edge.Outward();
        foreach (var (_, outside) in side.Blocks)
        {
            if (Math.Abs((alongX ? outside.Item1 : outside.Item2) + 0.5 - centre) > DoorHalfSpan) continue;
            var (x, z) = outside;
            while (Within(regions, (x, z))) { x += dirX; z += dirZ; }
            yield return new Column(x, z);
        }
    }

    private static bool Stands(BoardGround ground, Column column) =>
        ground.Filled.ContainsKey((column.X, column.Z)) || ground.Build.Contains((column.X, column.Z));

    // Whether ground or a build area lies just outside a door.
    private static bool OpensOnGround(IReadOnlyList<PgmRectangle> regions, AskedDoor door, BoardGround ground) =>
        DoorSpan(regions, door).Any(column => Stands(ground, column));

    // How near bare void comes to a door, in blocks: the square rings searched out from each block just outside it,
    // the room's own regions apart, ring 0 being the block itself; null where none lies nearer than DoorVoidBlocks.
    private static int? VoidNear(IReadOnlyList<PgmRectangle> regions, AskedDoor door, BoardGround ground) =>
        DoorSpan(regions, door)
            .Select(column => column.NearestWithin(DoorVoidBlocks - 1, near => !Within(regions, (near.X, near.Z)) && !Stands(ground, near))
                is { } empty ? column.StepsTo(empty) : (int?)null)
            .Min();

    // Each owner of the ground outside a side whose easiest crossing steps two blocks or more, with that step: a
    // block along the side a player crosses at one block or less is the way in, however steep the rest is.
    // The floor a hall's layer is walked on, every image's, by the layer the hall's floor is: its floor and the
    // passages of its entries. The surround standing beside them is no ground to step onto.
    private static Dictionary<string, IReadOnlyDictionary<(int X, int Z), int>> HallFloors(string layoutJson)
    {
        var halls = new Dictionary<string, IReadOnlyDictionary<(int X, int Z), int>>();
        foreach (var hall in SketchRasterizer.Enclosures(layoutJson).GroupBy(enclosure => enclosure.PartsLayer))
        {
            var floor = new Dictionary<(int X, int Z), int>();
            foreach (var enclosure in hall)
                foreach (var (cell, top) in enclosure.Floor.Concat(enclosure.Entries.SelectMany(entry => entry.Passage)))
                    floor.TryAdd(cell, top);
            halls[hall.Key] = floor;
        }
        return halls;
    }

    private static IEnumerable<(string Owner, int Step)> Steps(
        Wall side, IReadOnlyList<PgmRectangle> own, BoardGround ground, IReadOnlyDictionary<(int X, int Z), int> tops) =>
        side.Blocks
            .Where(pair => !Within(own, pair.Outside) && ground.Filled.ContainsKey(pair.Outside))
            .Select(pair => (Owner: ground.Filled[pair.Outside].Owner, Step: Step.Across(new BlockEdge(pair.Inside, pair.Outside), tops)))
            .Where(crossing => crossing.Step is not null)
            .GroupBy(crossing => crossing.Owner)
            .Select(group => (group.Key, group.Min(crossing => crossing.Step!.Value)))
            .Where(owner => !Step.IsWalked(owner.Item2));

    private static bool Within(IReadOnlyList<PgmRectangle> regions, (int X, int Z) cell) =>
        regions.Any(region => RegionSpan.HoldsBlock(region, cell.X, cell.Z));

    /// <summary>The line between a wall's ends, sampled in blocks along it and half a block out on each face. A wall
    /// that bends bars the approach its ends span, so that line is what the seam is asked of.</summary>
    private readonly struct Line(WallStructure wall)
    {
        private readonly double x1 = wall.Start.X, z1 = wall.Start.Z, dx = wall.End.X - wall.Start.X, dz = wall.End.Z - wall.Start.Z;

        public double Length => Math.Sqrt(dx * dx + dz * dz);

        /// <summary>The cell at <paramref name="along"/> blocks from the first end and <paramref name="across"/>
        /// blocks to its left.</summary>
        private (int, int) At(double along, double across)
        {
            var (ux, uz) = (dx / Length, dz / Length);
            return ((int)Math.Floor(x1 + ux * along - uz * across), (int)Math.Floor(z1 + uz * along + ux * across));
        }

        /// <summary>The owner of the first ground one block beyond either end, on either face; null where both
        /// ends stand over void.</summary>
        public string? Flank(BoardGround ground)
        {
            foreach (var along in new[] { -0.5, Length + 0.5 })
                foreach (var across in new[] { -0.5, 0.5 })
                    if (ground.Filled.TryGetValue(At(along, across), out var cell)) return cell.Owner;
            return null;
        }

        /// <summary>How many blocks of the wall stand with ground on both faces: the mouth it bars.</summary>
        public int Mouth(BoardGround ground)
        {
            var mouth = 0;
            for (var step = 0; step < (int)Math.Round(Length); step++)
                if (ground.Filled.ContainsKey(At(step + 0.5, -0.5)) && ground.Filled.ContainsKey(At(step + 0.5, 0.5))) mouth++;
            return mouth;
        }
    }

    private static bool Authored(StampId stamp) => string.IsNullOrEmpty(stamp.Kind) || stamp.Image == 0;

    // Two rectangles touch when they overlap or share a stretch of edge; meeting at a corner is not touching.
    private static IEnumerable<(int, int)> Cells(PgmRectangle rect) => RegionSpan.Cells(rect).Select(cell => (cell.X, cell.Z));

    // A piece and the owner of the ground it meets, where a group or a room owns it.
    private static string[] Subjects(string piece, string owner) => owner == SketchGround.GroundOwner ? [piece] : [piece, owner];

    private static string Named(string owner) => owner == SketchGround.GroundOwner ? "ground no group draws" : $"'{owner}'";

    // EL1: two terrain shapes on one layer meeting along a block edge where their tops differ by more than a
    // walked step, one finding per pair of shapes. The doors of spawns and wool rooms are SP8's and WL11's, so a
    // column inside a spawn's or a wool's region is left to them; a pair is named once, by its shape ids.
    private static IEnumerable<Finding> ShapeSteps(
        string layoutJson, MapIntent intent, IReadOnlyDictionary<string, Dictionary<(int X, int Z), int>> byLayer)
    {
        var rooms = intent.Spawns.SelectMany(spawn => spawn.Protection)
            .Concat((intent.Wools ?? []).SelectMany(wool => wool.Protection)).ToList();
        var seams = new Dictionary<(string Layer, string A, string B), (int Steepest, int Edges)>();
        var owners = SketchRasterizer.ShapeScopeOwners(layoutJson, shape => shape.Role is null);
        foreach (var layer in owners.Keys.Select(key => key.Layer).Distinct())
        {
            if (!byLayer.TryGetValue(layer, out var layerTops)) continue;
            string? ShapeAt(Column column) => owners.TryGetValue((layer, column.X, column.Z), out var owner) ? owner.Shape : null;
            var columns = owners.Keys.Where(key => key.Layer == layer).Select(key => new Column(key.X, key.Z));
            foreach (var edge in BlockEdge.Seams(columns, ShapeAt))
            {
                if (Step.Across(edge, layerTops) is not { } step) continue;
                if (Step.IsWalked(step) || Within(rooms, edge.Inside) || Within(rooms, edge.Outside)) continue;
                var (shape, next) = (ShapeAt(edge.Inside)!, ShapeAt(edge.Outside)!);
                var key = string.CompareOrdinal(shape, next) < 0 ? (layer, shape, next) : (layer, next, shape);
                var (steepest, edges) = seams.GetValueOrDefault(key);
                seams[key] = (Math.Max(steepest, step), edges + 1);
            }
        }
        foreach (var ((_, a, b), (steepest, edges)) in seams.OrderBy(seam => seam.Key))
            yield return Complaint(LayoutRules.UnwalkableStep,
                $"shapes '{a}' and '{b}' step up to {Wording.Count(steepest, "block")} where they meet, more than "
                + $"{Step.MaxWalk} block, along {Wording.Count(edges, "block edge")}",
                new Measurement(steepest, High: Step.MaxWalk), a, b);
    }

    private static Finding Complaint(string rule, string message, params string[] subjects) =>
        new(rule, message, Severity.Complaint, Subjects: subjects);

    private static Finding Complaint(string rule, string message, Measurement measured, params string[] subjects) =>
        new(rule, message, Severity.Complaint, Subjects: subjects, Measured: measured);
}
