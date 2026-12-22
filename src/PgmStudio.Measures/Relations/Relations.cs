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

    /// <summary>Whether the ground a tree stands on is soil it roots in, or null where no ground is under it.</summary>
    public static Reading? RootsInSoil(Space space, Subject subject) =>
        Cover.Under(space, subject.Thing()) is not { } ground ? null
            : new Reading(Blocks.RootsATree(ground.Id), Where: [ground.At], Says: $"it stands on {Blocks.Name(ground.Id, ground.Data)}");

    /// <summary>Whether the first subject shares no block and no block face with another piece of the second's kind.</summary>
    public static Reading SharesNoFace(Space space, Subject first, Subject second) =>
        Distance.Touching(space, first.Thing(), second.Word!) is { } met
            ? new Reading(false, Where: [met.At], Says: $"it meets {met.Piece} there", Against: met.Piece)
            : true;

    /// <summary>Whether no column of the first subject shares a side with a piece of the second's kind.</summary>
    public static Reading StandsApartFrom(Space space, Subject first, Subject second)
    {
        var own = first.BlocksIn(space.Record);
        var touching = Distance.Beside(space.Record, first, Subject.Columns(space.Record, second.Word!));
        return new Reading(touching.Count == 0, Where: [.. touching.Select(cell => (cell.X, own[cell].Lowest, cell.Z))]);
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

    private static Reading? Blockwise(Space space, Func<int, bool> asked, Func<VoxelWorld, int, int, int, bool> holds)
    {
        if (space.World is not { } world) return null;
        var blocks = space.Once(nameof(Blockwise), () => (IReadOnlyList<(int X, int Y, int Z, int Id)>)
        [
            .. space.Record.Every.Select(entry => entry.Cell).Distinct().OrderBy(cell => cell.Z).ThenBy(cell => cell.X)
                .SelectMany(cell => Enumerable.Range(0, VoxelWorld.MaxHeight).Reverse()
                    .Select(y => (cell.X, Y: y, cell.Z, world.GetBlock(cell.X, y, cell.Z).Id)))
                .Where(block => block.Id == Blocks.Bedrock || Blocks.Is(block.Id, BlockTag.Liquid)),
        ]);
        var broken = blocks.Where(block => asked(block.Id) && !holds(world, block.X, block.Y, block.Z)).Select(block => (block.X, block.Y, block.Z)).ToList();
        return new Reading(broken.Count == 0, Where: broken);
    }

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

    /// <summary>Whether a player who spawns there walks past every spawn room without placing a block.</summary>
    public static Reading? WalksOut(Space space, Subject spawn) =>
        PlacedReadings.At(space, spawn) is { Seat: var seat }
            ? new Reading(Ways.Out(space, seat).Count > 0, Where: [(seat.X, seat.Y - 1, seat.Z)]) : null;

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
        OffCentre(space, subject) is var (alongX, alongZ, reading) ? reading with { Holds = alongX % 2 == 0 && alongZ % 2 == 0 } : null;

    /// <summary>Whether the subject stands on the middle of the floor under it, or null where the widths rule that out.</summary>
    public static Reading? CentredOnFloor(Space space, Subject subject) =>
        OffCentre(space, subject) is var (alongX, alongZ, reading) && alongX % 2 == 0 && alongZ % 2 == 0 ? reading with { Holds = alongX == 0 && alongZ == 0 } : null;

    private static (int X, int Z, Reading Reading)? OffCentre(Space space, Subject subject)
    {
        if (Extent.Box(space.Record, subject) is not { Footprint: var own } box
            || RoomFloor.Under(space.Record, Column.Holding(own.CenterX, own.CenterZ)) is not { } floor) return null;
        var (alongX, alongZ) = (Alignment.Of(floor.X, own.X).OffCentre, Alignment.Of(floor.Z, own.Z).OffCentre);
        return (alongX, alongZ, new Reading(Where: [.. box.Blocks()],
            Says: $"{box.Width} by {box.Depth} over a floor {floor.Width} by {floor.Depth} at {floor.MinX},{floor.MinZ}..{floor.LastX},{floor.LastZ}, "
                + $"off its middle by {alongX / 2.0:0.#} along x and {alongZ / 2.0:0.#} along z"));
    }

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
