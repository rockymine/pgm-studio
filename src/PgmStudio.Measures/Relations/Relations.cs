using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>The named relations of a subject to everything else, each read off one measure with no value to set.</summary>
public static class Relations
{
    /// <summary>Whether no block outside the subject lies within one step of it, along all 26 neighbours.</summary>
    public static Reading Floats(Space space, Subject subject) => Distance.ToNearest(space.Record, subject, 1) is null;

    /// <summary>Whether the subject's lowest blocks rest on other blocks with no air under them somewhere.</summary>
    public static Reading StandsOnGround(Space space, Subject subject) =>
        HeightDifference.Local(space.Record, subject).Values.DefaultIfEmpty(-1).Min() == 0;

    /// <summary>Whether the subject shares a face with some other block, or meets none at all.</summary>
    public static Reading MeetsNothingAtCornersAlone(Space space, Subject subject)
    {
        var record = space.Record;
        var own = subject.BlocksIn(record);
        var around = new Dictionary<(int X, int Z), CourseSet>();
        foreach (var (x, z) in own.Keys)
            for (var acrossX = -1; acrossX <= 1; acrossX++)
                for (var acrossZ = -1; acrossZ <= 1; acrossZ++)
                {
                    var cell = (x + acrossX, z + acrossZ);
                    if (!around.ContainsKey(cell) && Subject.Others(record, cell, own) is { IsEmpty: false } others)
                        around[cell] = others;
                }
        return !BlockRelation.Of(own, around).TouchesOnlyAtCorners;
    }

    /// <summary>Whether every column beside the subject holds another block level with the subject's top.</summary>
    public static Reading LiesLevel(Space space, Subject subject) =>
        HeightDifference.Beside(space.Record, subject) is { Count: > 0 } drops && drops.Values.All(drop => drop == 0);

    /// <summary>Whether the subject and every thing joined to it, step by step, keep one step clear of the ground.</summary>
    public static Reading FloatsWithWhatItTouches(Space space, Subject subject)
    {
        var record = space.Record;
        var joined = new HashSet<PieceId> { subject.Thing() };
        var group = new Dictionary<(int X, int Z), CourseSet>(subject.BlocksIn(record));
        var reached = true;
        while (reached)
        {
            reached = false;
            foreach (var (x, z) in group.Keys.ToList())
                for (var acrossX = -1; acrossX <= 1; acrossX++)
                    for (var acrossZ = -1; acrossZ <= 1; acrossZ++)
                        foreach (var (piece, held, _) in record.StackAt(x + acrossX, z + acrossZ))
                        {
                            if (joined.Contains(piece)) continue;
                            if (held.Except(group.GetValueOrDefault((x + acrossX, z + acrossZ))).NearestTo(group[(x, z)]) is < 0 or > 1) continue;
                            if (piece.OfTheGround) return false;
                            joined.Add(piece);
                            foreach (var (cell, courses) in record.BlocksOf(piece))
                                group[cell] = group.GetValueOrDefault(cell).Union(courses);
                            reached = true;
                        }
        }
        return true;
    }

    /// <summary>Whether the record holds no block of the subject.</summary>
    public static Reading Absent(Space space, Subject subject) => Extent.Box(space.Record, subject) is null;

    /// <summary>Whether a player can stand beside the subject on the walked ground.</summary>
    public static Reading ReachableOnFoot(Space space, Subject subject) => space.SeatOf(subject) is not null;

    /// <summary>Whether some column of the subject has nothing built over its top.</summary>
    public static Reading OpenToTheSky(Space space, Subject subject) => Cover.Over(space, subject).Values.Any(roof => roof is null);

    /// <summary>Whether the first subject shares no block and no block face with another piece of the second's kind.</summary>
    public static Reading SharesNoFace(Space space, Subject first, Subject second) =>
        Distance.Touching(space, first.Thing(), second.Word!) is { } met
            ? new Reading(false, Where: [met.At], Says: $"it meets {met.Piece} there", Against: met.Piece)
            : true;

    /// <summary>Whether no column of the first subject shares a side with a piece of the second's kind.</summary>
    public static Reading StandsApartFrom(Space space, Subject first, Subject second)
    {
        if (space.Drawn) return Apart(space, first, second.Word!);
        var own = first.BlocksIn(space.Record);
        var touching = Distance.Beside(space.Record, first, Subject.Columns(space.Record, second.Word!));
        return new Reading(touching.Count == 0, Where: [.. touching.Select(cell => (cell.X, own[cell].Lowest, cell.Z))]);
    }

    private static Reading Apart(Space space, Subject first, string word)
    {
        if (StatedRoom.All(space).FirstOrDefault(room => room.Piece == first.Piece) is not { } own) return true;
        var touched = StatedRoom.All(space).Where(room => room.Word == word && string.Equals(room.Team, own.Team, StringComparison.OrdinalIgnoreCase))
            .Select(room => (Room: room, Shared: ShapeRelation.Of(own.Columns, room.Columns))).Where(beside => beside.Shared.SharesEdge).ToList();
        return touched is not [var (room, shared), ..] ? true
            : new Reading(false, Where: [.. own.Columns.Select(space.TopOf)], Subject: Subject.Region(own.Id), Against: Subject.Region(room.Id),
                Says: $"its room shares {Wording.Count(shared.EdgeLength, "block")} of edge with the room of '{room.Id}'");
    }

    /// <summary>Whether a goal hangs over as much air as its float, or null where no float is asked.</summary>
    public static Reading? KeepsItsFloat(Space space, Subject goal)
    {
        if (space.World is not { } world) return null;
        var asked = (space.Stated.Destroyables ?? []).Where(stated => !stated.Grounded).Select(stated => (stated.Stamp, stated.Float, stated.StampsOff))
            .Concat((space.Stated.Cores ?? []).Select(core => (core.Stamp, core.Float, core.StampsOff)))
            .Where(stated => stated.Stamp == goal.Piece && StampSwitches.On(stated.StampsOff, StampSwitches.FloatCheck)).ToList();
        if (asked is not [var (_, wanted, _), ..]) return null;
        var own = goal.BlocksIn(space.Record);
        var air = own.ToDictionary(column => column.Key, column => Enumerable.Range(1, Math.Max(0, column.Value.Lowest - 1)).Reverse()
            .TakeWhile(y => world.GetBlock(column.Key.X, y, column.Key.Z).Id is Blocks.Air or Blocks.Chest).Count());
        var least = air.Values.Min();
        return new Reading(least >= wanted, Where: [.. air.Where(column => column.Value == least).Select(column => (column.Key.X, own[column.Key].Lowest, column.Key.Z)).Order()],
            Says: $"{least} blocks of air under it, its float is {wanted}");
    }

    /// <summary>Whether a piece at course 0 shares a column with the ground, or null for one higher up.</summary>
    public static Reading? OffTheBareFloor(Space space, Subject subject) =>
        space.Surface is { } surface && subject.BlocksIn(space.Record) is var own && own.Values.Min(courses => courses.Lowest) == 0
            ? new Reading(own.Keys.Any(surface.ContainsKey), Says: "it stands on the bottom of the world with no ground in any of its columns") : null;

    /// <summary>Whether both ends of a road lie at a piece, a cave mouth, another road or the void.</summary>
    public static Reading? EndsAtAPlace(Space space, Subject road, Subject other)
    {
        if (space.Surface is not { } surface || Readings.Line(space, road) is not { } line) return null;
        var carved = space.Record.Steps.Where(step => step.Stage == BuildStages.Caves).ToList();
        var roads = Readings.Paths(space).Where(path => path != road.Piece).Select(path => Readings.Line(space, path)!.ToHashSet()).ToList();
        var nowhere = new[] { line[0], line[^1] }.Distinct().Where(end => !(Built(end) || Mouth(end) || Void(end) || roads.Any(path => path.Contains(end)))).ToList();
        return new Reading(nowhere.Count == 0, Where: [.. nowhere.Select(end => space.TopOf(end))],
            Says: $"it ends at {string.Join(" and ", nowhere.Select(end => $"({end.X}, {end.Z})"))}, on no objective, {other.Word}, cave mouth, other road or void");

        bool Built((int X, int Z) end) => space.Record.StackAt(end.X, end.Z).Any(held => held.Piece.Kind == other.Word || Objectives.Contains(held.Piece.Kind));
        bool Mouth((int X, int Z) end) => surface.TryGetValue(end, out var top)
            && carved.Any(step => step.CoursesAt(end) is { IsEmpty: false } wrote && wrote.Highest >= top - 1);
        bool Void((int X, int Z) end) => surface.ContainsKey(end) && ((Column)end).Beside().Any(near => !surface.ContainsKey(near));
    }

    /// <summary>Whether a spawn reaches a place inside the house, or null where nobody can stand in it.</summary>
    public static Reading? EnteredOnFoot(Space space, Subject subject) =>
        Inside(space, subject) is { } inside
            ? new Reading(inside.Any(space.Reached.ContainsKey), Where: [.. inside.Select(place => (place.X, place.Y - 1, place.Z))]) : null;

    /// <summary>Whether the house's floor shows no side, or null where nobody can stand in it.</summary>
    public static Reading? FloorHidden(Space space, Subject subject)
    {
        if (space.World is not { } world || Inside(space, subject) is not { } inside) return null;
        var level = inside.Min(place => place.Y) - 1;
        var shown = subject.BlocksIn(space.Record).Where(column => column.Value.Contains(level)).Select(column => column.Key)
            .Where(cell => Cover.Faces(world, cell.X, level, cell.Z, id => id == Blocks.Air).Any(face => face.Y == 0)).ToList();
        return new Reading(shown.Count == 0, Where: [.. shown.Select(cell => (cell.X, level, cell.Z))]);
    }

    /// <summary>The kinds and parts whose bedrock may face the air.</summary>
    public static readonly IReadOnlyList<(string Kind, string Part)> BedrockShown =
    [
        (PieceKinds.Wall, StampParts.Wall),
        (PieceKinds.WoolMonument, StampParts.Pedestal),
        (PieceKinds.Observer, StampParts.Floor),
        (PieceKinds.Observer, StampParts.Holders),
    ];

    /// <summary>Whether no bedrock is seen from the air outside <see cref="BedrockShown"/>.</summary>
    public static Reading? BedrockHidden(Space space, Subject map) =>
        Blockwise(space, id => id == Blocks.Bedrock, (world, x, y, z) =>
        {
            var held = space.Record.BlockAt(x, y, z);
            var below = held?.Piece.Kind != PieceKinds.Enclosure;
            return !Cover.Faces(world, x, y, z, id => id == Blocks.Air).Any(face => face.Y > 0 || (y > 0 && (face.Y == 0 || below)))
                || BedrockShown.Any(shown => held?.Piece.Kind == shown.Kind && held?.Part == shown.Part);
        });

    /// <summary>Whether every fluid block is walled in, open only to the void or to a fall into fluid.</summary>
    public static Reading? FluidHeld(Space space, Subject map) =>
        Blockwise(space, id => Blocks.Is(id, BlockTag.Liquid), (world, x, y, z) => y == 0
            || !Cover.Faces(world, x, y, z, id => id == Blocks.Air).Where(face => face.Y <= 0).Any(face =>
            {
                var beside = new Column(x, z).Shifted(face.X, face.Z);
                return !Extent.Void(world, space.Record, beside.X, beside.Z)
                    && (face.Y < 0 || !Blocks.Is(world.GetBlock(beside.X, y - 1, beside.Z).Id, BlockTag.Liquid));
            }));

    /// <summary>Whether every fluid block meets another fluid block along a face.</summary>
    public static Reading? FluidJoined(Space space, Subject map) =>
        Blockwise(space, id => Blocks.Is(id, BlockTag.Liquid), (world, x, y, z) => y == 0
            || Cover.Faces(world, x, y, z, id => Blocks.Is(id, BlockTag.Liquid)).Count > 0);

    /// <summary>Whether a stated theme painted the top block of each ground column.</summary>
    public static Reading? GroundPainted(Space space, Subject map) => Sweep(space, block => block.Top && block.Y > 0, (_, x, y, z) =>
        space.Record.BlockAt(x, y, z) is not { Piece.OfTheGround: true, Laid.Stage: BuildStages.Ground } held
        || held.Coloured?.Piece is { Kind: PieceKinds.Paint, Unit: not PieceDefaults.Theme });

    /// <summary>The kinds and parts bedrock may be laid in; a null part allows every part of the kind.</summary>
    public static readonly IReadOnlyList<(string Kind, string? Part)> BedrockAllowed =
    [
        (PieceKinds.Enclosure, null),
        (PieceKinds.Wall, StampParts.Wall),
        (PieceKinds.WoolMonument, StampParts.Pedestal),
        (PieceKinds.WoolMonument, StampParts.Plate),
        (PieceKinds.Destroyable, StampParts.Plate),
        (PieceKinds.Destroyable, StampParts.Core),
        (PieceKinds.Core, StampParts.Plate),
        (PieceKinds.Observer, StampParts.Floor),
        (PieceKinds.Observer, StampParts.Holders),
    ];

    /// <summary>Whether bedrock stands only in a part of <see cref="BedrockAllowed"/> or as the world's floor.</summary>
    public static Reading? BedrockWhereAllowed(Space space, Subject map) => Blockwise(space, id => id == Blocks.Bedrock, (_, x, y, z) =>
    {
        var held = space.Record.BlockAt(x, y, z);
        return (y == 0 && held is null or { Piece.OfTheGround: true })
            || BedrockAllowed.Any(allowed => held?.Piece.Kind == allowed.Kind && (allowed.Part is null || held?.Part == allowed.Part));
    });

    /// <summary>Whether no surfacing block lies under another, or under a block of the ground that laid it.</summary>
    public static Reading? SurfaceOneCourse(Space space, Subject map)
    {
        var read = Sweep(space, block => Blocks.Is(block.Id, block.Data, BlockTag.Surfacing), (world, x, y, z) =>
            world.GetBlock(x, y + 1, z) is var (over, data) && !Blocks.Is(over, data, BlockTag.Surfacing)
            && !(Blocks.Is(over, BlockTag.Full) && OfTheGround(x, y, z) && OfTheGround(x, y + 1, z)));
        var themes = (read?.Where ?? []).Select(at => space.Record.BlockAt(at.X, at.Y, at.Z)?.Coloured?.Piece.Unit)
            .OfType<string>().Distinct().Order(StringComparer.Ordinal).ToList();
        return themes.Count == 0 ? read : read! with { Says = $"painted by {string.Join(", ", themes)}" };

        bool OfTheGround(int x, int y, int z) => space.Record.BlockAt(x, y, z)?.Piece.OfTheGround == true;
    }

    /// <summary>Whether every layer of ice on snow with a block over it is hidden at its sides.</summary>
    public static Reading? IceOffSnow(Space space, Subject map)
    {
        return Sweep(space, block => Ice.Holds(block.Id, block.Data) && OfTheGround(space, block), (world, x, y, z) =>
            y == 0 || world.GetBlock(x, y - 1, z) is var (under, data) && !Snow.Holds(under, data)
            || !Blocks.Is(world.GetBlock(x, y + 1, z).Id, BlockTag.Full)
            || !new Column(x, z).Beside().Any(side => Open(world, side, y) && Open(world, side, y - 1)));

        static bool Open(VoxelWorld world, Column side, int y) => !Blocks.Is(world.GetBlock(side.X, y, side.Z).Id, BlockTag.Full | BlockTag.Liquid);
    }

    /// <summary>Whether half the ice of the ground lies in patches of a course with more blocks than stone beside them.</summary>
    public static Reading? IceTogether(Space space, Subject map)
    {
        if (space.World is not { } world) return null;
        var ice = Swept(space, world).Where(block => Ice.Holds(block.Id, block.Data) && OfTheGround(space, block)).ToList();
        var scattered = ice.GroupBy(block => block.Y)
            .SelectMany(course => Columns.Of(course.Select(block => new Column(block.X, block.Z))).Components().Where(patch => Stone(patch, course.Key) >= patch.Count)
                .SelectMany(patch => patch.Select(cell => (cell.X, course.Key, cell.Z)))).ToList();
        return scattered.Count * 2 <= ice.Count ? new Reading(true, Where: [])
            : new Reading(false, Where: scattered, Says: $"{scattered.Count} of {ice.Count} blocks of ice stand scattered in stone");

        int Stone(Columns patch, int y) => patch.Grown(1, Neighbours.Four).Count(cell => !patch.Contains(cell)
            && world.GetBlock(cell.X, y, cell.Z) is var (id, data) && Greys.Holds(id, data));
    }

    private static readonly BlockGroup Ice = BlockGroups.Named("ice")!, Snow = BlockGroups.Named(BlockGroups.Snow)!, Greys = BlockGroups.Named(BlockGroups.Greys)!;

    private static bool OfTheGround(Space space, SweptBlock block) => space.Record.BlockAt(block.X, block.Y, block.Z)?.Piece.OfTheGround == true;

    private static Reading? Blockwise(Space space, Func<int, bool> asked, Func<VoxelWorld, int, int, int, bool> holds) =>
        Sweep(space, block => asked(block.Id), holds);

    private static Reading? Sweep(Space space, Func<SweptBlock, bool> asked, Func<VoxelWorld, int, int, int, bool> holds)
    {
        if (space.World is not { } world) return null;
        var broken = Swept(space, world).Where(block => asked(block) && !holds(world, block.X, block.Y, block.Z)).Select(block => (block.X, block.Y, block.Z)).ToList();
        return new Reading(broken.Count == 0, Where: broken);
    }

    private static IReadOnlyList<SweptBlock> Swept(Space space, VoxelWorld world) => space.Once(nameof(Swept), () =>
    {
        var swept = new List<SweptBlock>();
        foreach (var (x, z) in space.Record.Every.Select(entry => entry.Cell).Distinct().OrderBy(cell => cell.Z).ThenBy(cell => cell.X))
        {
            var top = true;
            for (var y = VoxelWorld.MaxHeight - 1; y >= 0; y--)
            {
                var (id, data) = world.GetBlock(x, y, z);
                if (id == Blocks.Air) continue;
                if (top || id == Blocks.Bedrock || Blocks.Is(id, BlockTag.Liquid) || Blocks.Is(id, data, BlockTag.Surfacing) || Ice.Holds(id, data)) swept.Add(new(x, y, z, id, data, top));
                top = false;
            }
        }
        return swept;
    });

    private readonly record struct SweptBlock(int X, int Y, int Z, int Id, int Data, bool Top);

    private static IReadOnlyList<WalkPlace>? Inside(Space space, Subject subject) =>
        space.Ground is { } ground ? space.Once(nameof(Cover.Inside), () => Cover.Inside(space.Record, ground)).GetValueOrDefault(subject.Thing()) : null;

    /// <summary>Whether no strip a player walks lies between a room's wall and the void.</summary>
    public static Reading? VoidAtWalls(Space space, Subject room)
    {
        if (space.Ground is null || PlacedReadings.Faces(space, room) is not { } faces) return null;
        var rect = Extent.Box(space.Record, room)!.Value.Footprint;
        var reached = space.Once("reached cells", () => space.Reached.Keys.ToLookup(place => place.Cell));
        var strip = faces.Where(face => face.OnVoid).SelectMany(face => Columns.Of(rect.Strip(face.Side, Extent.FaceReach)))
            .SelectMany(cell => reached[cell]).Distinct().Select(place => (place.X, place.Y - 1, place.Z)).ToList();
        return new Reading(strip.Count == 0, Where: strip);
    }

    /// <summary>Whether each door of a room opens onto a place one step from its sill.</summary>
    public static Reading? DoorsMeetGround(Space space, Subject room)
    {
        if (space.Ground is not { } ground) return null;
        var sills = RoomFloor.Doors(space.Record, ground, room).GroupBy(entry => entry.Door)
            .Where(door => !door.Any(entry => ground.Stacks.TryGetValue(entry.Out, out var stack)
                && stack.Any(place => Step.IsWalked(place.Y - door.Key.Y))))
            .Select(door => (door.Key.X, door.Key.Y - 1, door.Key.Z)).ToList();
        return new Reading(sills.Count == 0, Where: sills);
    }

    /// <summary>Whether the floor of a score box's door meets the ground before it without a step.</summary>
    public static Reading? DoorFloorLevel(Space space, Subject box)
    {
        if (space.Ground is not { } ground || FrameOf(space, box) is not { } frame) return null;
        var floor = space.Record.BlocksOf(box.Thing(), StampParts.Floor);
        if (floor.Count == 0) return null;
        var sills = floor.Select(held => (At: held.Key, Top: held.Value.Highest, Out: frame.ToMap(frame.ToLocal(held.Key).Shifted(0, 1))))
            .Where(sill => !floor.ContainsKey(sill.Out))
            .Where(sill => !(ground.Stacks.TryGetValue(sill.Out, out var stack) && stack.Any(place => place.Y == sill.Top + 1)))
            .Select(sill => (sill.At.X, sill.Top, sill.At.Z)).ToList();
        return new Reading(sills.Count == 0, Where: sills);
    }

    /// <summary>Whether cobweb fills the row before a scoring zone and none stands inside the zone.</summary>
    public static Reading? ZoneBehindDoor(Space space, Subject box)
    {
        if (space.World is not { } world || FrameOf(space, box) is not { } frame
            || space.Stated.ScoreBoxes?.FirstOrDefault(stated => stated.Stamp == box.Piece) is not { } score) return null;
        var web = Enumerable.Range(0, frame.ToLocal(score.Box.Footprint).Width).Select(along => frame.ToMap(new Column(along, 0)))
            .Select(at => (at.X, score.Box.MinY, at.Z)).ToList();
        var faults = web.Where(at => world.GetBlock(at.X, at.MinY, at.Z).Id != Blocks.Cobweb)
            .Concat(score.Box.Blocks().Where(at => world.GetBlock(at.X, at.Y, at.Z).Id == Blocks.Cobweb)).ToList();
        return new Reading(faults.Count == 0, Where: faults);
    }

    private static Frame? FrameOf(Space space, Subject subject) =>
        space.Record.Pieces.FirstOrDefault(piece => piece.Id == subject.Piece)?.Placement.Frame;

    /// <summary>Whether a player who spawns there walks past every spawn room without placing a block.</summary>
    public static Reading? WalksOut(Space space, Subject spawn) =>
        PlacedReadings.At(space, spawn) is { Seat: var seat }
            ? new Reading(Ways.Out(space, seat, spawn.Word!).Count > 0, Where: [(seat.X, seat.Y - 1, seat.Z)]) : null;

    /// <summary>Whether nothing is built into the courses a player spawns in.</summary>
    public static Reading? PointClear(Space space, Subject spawn)
    {
        if (space.Stated.Spawns.FirstOrDefault(stated => stated.Stamp == spawn.Piece) is not { } stated) return null;
        var (x, y, z) = Space.BlockHolding(space.Standing!.PointOf(stated));
        var built = Enumerable.Range(y, Walk.Headroom).Where(course => space.Record.BlockAt(x, course, z) is not null)
            .Select(course => (x, course, z)).ToList();
        return new Reading(built.Count == 0, Where: built);
    }

    /// <summary>Whether the subject shares the odd or even width of the floor under it, or null over no rectangle.</summary>
    public static Reading? SharesFloorWidth(Space space, Subject subject) =>
        OffCentre(space, subject) is var (alongX, alongZ, reading) ? reading with { Holds = alongX % 1 == 0 && alongZ % 1 == 0 } : null;

    /// <summary>Whether the subject stands on the middle of the floor under it, or null where the widths rule that out.</summary>
    public static Reading? CentredOnFloor(Space space, Subject subject) =>
        OffCentre(space, subject) is var (alongX, alongZ, reading) && alongX % 1 == 0 && alongZ % 1 == 0 ? reading with { Holds = alongX == 0 && alongZ == 0 } : null;

    private static (double X, double Z, Reading Reading)? OffCentre(Space space, Subject subject)
    {
        if (Extent.Box(space.Record, subject) is not { Footprint: var own } box
            || RoomFloor.Under(space.Record, Column.Holding(own.CenterX, own.CenterZ)) is not { } floor) return null;
        var (alongX, alongZ) = Distance.OffMiddle(floor, own);
        return (alongX, alongZ, new Reading(Where: [.. box.Blocks()],
            Says: $"{box.Width} by {box.Depth} over a floor {floor.Width} by {floor.Depth} at {floor.MinX},{floor.MinZ}..{floor.LastX},{floor.LastZ}, "
                + $"off its middle by {alongX:0.#} along x and {alongZ:0.#} along z"));
    }

    /// <summary>The kinds an enclosure is built to hold.</summary>
    public static readonly IReadOnlySet<string> Objectives = new HashSet<string>
    {
        PieceKinds.Spawn, PieceKinds.WoolRoom, PieceKinds.WoolMonument, PieceKinds.Destroyable, PieceKinds.Core,
        PieceKinds.ControlPoint, PieceKinds.FlagPost,
    };

    /// <summary>Whether a column of the subject holds a block of one of the <see cref="Objectives"/>; its corners are named.</summary>
    public static Reading? HoldsAnObjective(Space space, Subject subject) =>
        Extent.Box(space.Record, subject) is { } box
            ? new Reading(subject.BlocksIn(space.Record).Keys.Any(cell => space.Record.StackAt(cell.X, cell.Z).Any(held => Objectives.Contains(held.Piece.Kind))),
                Where: [(box.MinX, box.MinY, box.MinZ), (box.LastX, box.LastY, box.LastZ)])
            : null;

    /// <summary>Whether a wall closes its way, with no place to stand past its ends.</summary>
    public static Reading? NotRounded(Space space, Subject wall)
    {
        if (space.Ground is not { } ground || Extent.Box(space.Record, wall) is not { } box) return null;
        var run = Columns.Of(wall.BlocksIn(space.Record).Keys.Select(cell => (Column)cell));
        Side[] outward = box.Width >= box.Depth ? [Side.West, Side.East] : [Side.North, Side.South];
        var past = outward.SelectMany(side => side.Outward() is var (dx, dz) ? run.Shifted(dx, dz).Except(Columns.Of(run.Bounds)) : Columns.Empty)
            .Where(cell => ground.Stacks.ContainsKey(cell)).SelectMany(cell => ground.Stacks[cell])
            .Where(place => place.Y >= box.MinY && place.Y <= box.LastY + 1)
            .Select(place => (place.X, place.Y - 1, place.Z)).ToList();
        return new Reading(past.Count == 0, Where: past);
    }

    /// <summary>Whether the nearest other copy of a drawn piece's recipe stands at another turn, or null without one.</summary>
    public static Reading? NearestCopyTurned(Space space, Subject subject) =>
        Copies.Closest(space, subject.Thing()) is var (piece, other)
            ? new Reading(other.Placement.Frame.Turn != piece.Placement.Frame.Turn, Where: Copies.At(space, piece), Says: Copies.Words(piece), Against: other.Id)
            : null;

    /// <summary>The kinds that count as a thing over a goal.</summary>
    public static readonly IReadOnlyList<string> Roofing =
        [PieceKinds.House, PieceKinds.Schematic, PieceKinds.Tree, PieceKinds.Boulder, PieceKinds.Cloud, PieceKinds.Wall,
         PieceKinds.Spawn, PieceKinds.WoolRoom];

    /// <summary>Whether no thing of a <see cref="Roofing"/> kind roofs the seat at a goal, or null where nobody stands there.</summary>
    public static Reading? UnderNoThing(Space space, Subject subject)
    {
        if (Lookout.Of(space, subject) is not { } sought) return null;
        if (sought.Roof is not var (x, y, z) || space.Record.BlockAt(x, y, z)?.Piece is not { } owner || !Roofing.Contains(owner.Kind)) return true;
        return new Reading(false, Where: [.. sought.Box.Blocks()], Says: $"roofed at {x},{y},{z} by {owner}", Against: owner);
    }

    /// <summary>Whether a player can walk from where one stands at the first subject to where one stands at the second.</summary>
    public static Reading WalkableBetween(Space space, Subject first, Subject second) => Distance.Walked(space, first, second) is not null;

    /// <summary>Whether a player standing where one reaches the first subject sees the second.</summary>
    public static Reading InSightOf(Space space, Subject first, Subject second) =>
        space.SeatOf(first) is { } seat && Sightline.Sees(space, seat, second) == true;
}
