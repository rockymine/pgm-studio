using PgmStudio.Minecraft.Anvil;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>Takes a measure of one subject; no reading means nothing breaks the limit, and null that there is nothing to judge.</summary>
/// <param name="space">What may be read.</param>
/// <param name="subject">The one piece, part or map measured.</param>
/// <param name="against">The other piece measured to, or null.</param>
/// <param name="broken">The first whole value that breaks the limit.</param>
public delegate IEnumerable<Reading>? TakesReading(Space space, Subject subject, Other? against, int broken);

internal static class Readings
{
    internal static IEnumerable<Reading>? VoidClosed(Space space, Subject subject, Other? against, int broken) =>
        EnclosureVoids.Of(space, subject) is not var (beside, closed) ? null
        : [beside.IsEmpty ? new(false, Says: "no void beside its floor") : new(Value: closed.Count, Where: [.. closed], Says: $"{closed.Count} of the {beside.Count} columns of its void hold a block under the roof")];

    internal static IEnumerable<Reading>? Across(Space space, Subject subject, Other? against, int broken)
    {
        if (space.Regions is null && against!.Subjects.All(other => PlayRegions.All.Contains(other.Word))) return null;
        if (Distance.Across(space, subject, against!, broken) is not { } near) return [];
        var word = near.Piece is not null ? against!.Word
            : against!.Subjects.First(other => space.Regions!.GetValueOrDefault(other.Word!)?.Contains(near.At) == true).Word!;
        var blocks = subject.BlocksIn(space.Record).OrderBy(column => column.Key).Select(column => (column.Key.X, column.Value.Lowest, column.Key.Z));
        return
        [
            new(Value: near.Columns, Where: [.. blocks], Against: near.Piece ?? Subject.Region(word),
                Says: $"{Wording.Count(near.Columns, "block")} from {near.Piece?.Stated ?? word} at ({near.At.X}, {near.At.Z})"
                    + (word == PlayRegions.DoorApproach && RoomFloor.ApproachAt(space.Record, space.Regions![word], near.At) is { } strip ? $", {strip}" : "")),
        ];
    }

    internal static IEnumerable<Reading>? Tilt(Space space, Subject subject, Other? against, int broken) =>
        Line(space, subject) is { } line
            ? Stations(space, subject, line, HeightDifference.Across(space, subject, line, HeightDifference.SideReach), broken, "blocks higher on one side")
            : null;

    internal static IEnumerable<Reading>? Climb(Space space, Subject subject, Other? against, int broken) =>
        Line(space, subject) is { } line
            ? Stations(space, subject, line, HeightDifference.Along(space, subject, line), broken, "blocks from one station to the next", between: true)
            : null;

    internal static IEnumerable<Reading>? RoadLeft(Space space, Subject map, Other? against, int broken)
    {
        if (space is not { World: not null, Layout.Pieces: { } pieces }) return null;
        var roads = pieces.Where(stated => map.Takes(space.Record, stated.Piece))
            .Select(stated => (stated.Piece, Widths: RoadWidths.Of(space, stated, against!))).Where(road => road.Widths is not null).ToList();
        return roads.Count == 0 ? null
            : from road in roads
              from taken in road.Widths!.GroupBy(width => width.By)
              let narrowest = taken.MinBy(width => width.Left)
              select new Reading(Value: narrowest.Left, Where: [.. taken.SelectMany(width => width.Taken).Distinct().Order()], Subject: road.Piece, Against: taken.Key,
                  Says: $"{taken.Key.Stated} stands on {narrowest.Taken.Count} of the {Wording.Count(narrowest.Drawn, "column")} across the road at ({narrowest.Taken[0].X}, {narrowest.Taken[0].Z})");
    }

    internal static IEnumerable<Reading>? Lost(Space space, Subject subject, Other? against, int broken) =>
        subject.Kind == SubjectKind.Map ? Losers(space, subject).SelectMany(piece => (Lost(space, space.Whole(piece), against, broken) ?? []).Select(lost => lost with { Subject = space.Whole(piece) }))
        : Losing(space, subject).Where(loss => against?.Names(space.Record, loss.By.Piece) != false).ToList() is { Count: > 0 } lost ? [Of(lost, lost.Sum(loss => loss.Courses.Count), "taken by", loss => loss.By.Piece)] : [];

    private static IEnumerable<PieceId> Losers(Space space, Subject map) =>
        space.Lost.Keys.Where(piece => map.Takes(space.Record, piece)).OrderBy(piece => $"{piece}", StringComparer.Ordinal);

    internal static IEnumerable<Reading>? PropsShareLost(Space space, Subject map, Other? against, int broken) =>
        from piece in Losers(space, map)
        let subject = new Subject(piece, against?.Word)
        let lost = Losing(space, subject).Where(loss => !loss.By.Piece.OfTheGround).ToList()
        where lost.Count > 0
        select SharedOut(space, subject, lost) with { Subject = space.Whole(piece) };

    internal static IEnumerable<Reading>? ShareLost(Space space, Subject subject, Other? against, int broken) =>
        Losing(space, subject).Where(loss => against?.Names(space.Record, loss.By.Piece) != false).ToList() is { Count: > 0 } lost ? [SharedOut(space, subject, lost)] : [];

    private static Reading SharedOut(Space space, Subject subject, IReadOnlyList<Loss> lost) =>
        Of(lost, Math.Round(Losses.Share(space.Record, subject, lost), 3), "taken by", loss => loss.By.Piece);

    internal static IEnumerable<Reading>? Foreign(Space space, Subject subject, Other? against, int broken) =>
        Contents.Foreign(space.Record, subject.OnePiece()) is { Count: > 0 } foreign
            ? [new(Value: foreign.Count, Where: [.. foreign.Select(block => block.At)], Against: foreign[0].Piece, Says: $"{foreign.Count} blocks of other pieces")] : [];

    internal static IEnumerable<Reading>? Missing(Space space, Subject map, Other? against, int broken) =>
        space is not { World: { } world, Layout.Pieces: { } pieces } ? null
        : against is not null ? WithheldBlocks.Of(space, pieces.Where(stated => map.Takes(space.Record, stated.Piece)), against)
        : from stated in pieces
          where map.Takes(space.Record, stated.Piece)
          let missing = Lacked(space, world, stated)
          where missing.Count > 0
          let held = missing.GroupBy(at => space.Record.BlockAt(at.X, at.Y, at.Z)?.Piece.Stated).OrderByDescending(each => each.Count()).ThenBy(each => each.Key, StringComparer.Ordinal)
          select new Reading(Value: missing.Count, Where: missing, Subject: stated.Piece,
              Says: $"{missing.Count} of its {stated.Blocks.Count} blocks missing: {string.Join(", ", held.Select(each => each.Key is { } by ? $"{each.Count()} held by {by}" : $"{each.Count()} left as air"))}");

    // An object lacks a block another piece holds, alike or not, the observer's platform and its own other images left out; a house or boulder lacks only a different block.
    private static List<BlockPlace> Lacked(Space space, VoxelWorld world, StatedPiece stated)
    {
        var whole = stated.Piece.Kind == PieceKinds.Object;
        var differing = Contents.Missing(world, stated).ToHashSet();
        return [.. stated.Blocks.Select(block => new BlockPlace(block.X, block.Y, block.Z)).Distinct()
            .Where(at => space.Record.BlockAt(at.X, at.Y, at.Z)?.Piece is var holder && holder != stated.Piece
                && (!whole || (holder?.Kind != PieceKinds.Observer && !SameThing(holder, stated.Piece)))
                && (differing.Contains(at) || (whole && holder is not null)))];
    }

    private static bool SameThing(PieceId? holder, PieceId piece) => holder is { } other && (other.Kind, other.Unit) == (piece.Kind, piece.Unit);

    internal static IEnumerable<Reading>? Within(Space space, Subject subject, Other? against, int broken) =>
        against is null ? StatedReadings.Covered(space, subject) : Shared(space, subject, Extent.Within(space.Record, subject, against.Word));

    internal static IEnumerable<Reading>? OverVoid(Space space, Subject subject, Other? against, int broken)
    {
        if (space.World is null) return null;
        var over = subject.BlocksIn(space.Record).Where(own => Extent.Void(space, own.Key)).OrderBy(own => own.Key).ToList();
        return [new(Value: over.Count, Where: [.. over.Select(own => new BlockPlace(own.Key.X, own.Value.Lowest, own.Key.Z))],
            Says: over is [var first, ..] ? $"{Wording.Count(over.Count, "column")} of it over void, first at ({first.Key.X}, {first.Key.Z})" : "no column of it over void")];
    }

    internal static IEnumerable<Reading>? Inside(Space space, Subject subject, Other? against, int broken) =>
        Shared(space, subject, Extent.Inside(space.Record, subject, against!));

    private static IEnumerable<Reading> Shared(Space space, Subject subject, IReadOnlyDictionary<PieceId, List<Column>> pieces)
    {
        var own = subject.BlocksIn(space.Record);
        return pieces.Select(shared => new Reading(Value: shared.Value.Count, Against: shared.Key,
            Where: [.. shared.Value.Select(cell => (cell.X, own[cell].Highest, cell.Z))], Says: $"{shared.Value.Count} columns inside {shared.Key.Stated}"));
    }

    private static IReadOnlyList<Loss> Losing(Space space, Subject subject) =>
        [.. space.Lost.GetValueOrDefault(subject.OnePiece(), []).Where(loss => loss.How != Taken.Coloured && (subject.Part is null || StampParts.Within(loss.Part, subject.Part)))];

    internal static Reading Of(IReadOnlyList<Loss> losses, double value, string words, Func<Loss, PieceId> other)
    {
        var others = losses.GroupBy(other).Select(group => (Piece: group.Key, Blocks: group.Sum(loss => loss.Courses.Count)))
            .OrderByDescending(group => group.Blocks).ThenBy(group => group.Piece.ToString(), StringComparer.Ordinal).ToList();
        return new(Value: value, Where: [.. losses.SelectMany(loss => loss.Blocks).Order()], Against: others[0].Piece,
            Says: string.Join(", ", others.Select(group => $"{group.Blocks} blocks {words} {group.Piece.Stated}")));
    }

    internal static IEnumerable<Reading>? Lips(Space space, Subject subject, Other? against, int broken) =>
        Ground(space) is { } ground ? Runs(space, GroundJoins.Lips(ground), broken) : null;

    internal static IEnumerable<Reading>? FlatJoins(Space space, Subject subject, Other? against, int broken) =>
        Ground(space) is { } ground ? Runs(space, GroundJoins.FlatJoins(ground), broken) : null;

    internal static IEnumerable<Reading>? Unheld(Space space, Subject subject, Other? against, int broken) => Loose(space, subject, against!, touching: false);

    internal static IEnumerable<Reading>? HeldAtCorner(Space space, Subject subject, Other? against, int broken) => Loose(space, subject, against!, touching: true);

    internal static IEnumerable<Reading>? Unwalked(Space space, Subject subject, Other? against, int broken)
    {
        if (space.Ground is not { } ground) return null;
        var standing = space.Once(nameof(Distance.Standing), () => Distance.Standing(space, ground));
        if (!standing.TryGetValue(subject.OnePiece(), out var places)) return null;
        if (places.Any(space.Walked.Contains)) return [];
        return
        [
            new(Value: places.Count, Where: [.. places.Select(place => (place.X, place.Y - 1, place.Z))],
                Says: $"no spawn walks to its {places.Count} places to stand on"),
        ];
    }

    internal static IEnumerable<Reading>? TurnsUnused(Space space, Subject subject, Other? against, int broken) =>
        Copies.Unused(space, subject.OnePiece()) is not { } unused || space.Record.Listed(subject.OnePiece()) is not { } piece ? null
        : unused > 0 && Copies.LikeNeighbours(space, subject.OnePiece()) ? []
        : [new(Value: unused, Where: Copies.At(space, piece), Says: $"{Copies.Words(piece)}, {unused} turns unused by its copies")];

    internal static IEnumerable<Reading>? UnlikeItsImage(Space space, Subject map, Other? against, int broken)
    {
        if (Images.Unlike(space, map.Without ?? [], map.Apart) is not { } unlike) return null;
        return Columns.Of(unlike.Keys).Components().Where(patch => patch.Count >= broken).Select(patch =>
        {
            var owners = patch.GroupBy(cell => space.Record.BlockAt(unlike[cell].At.X, unlike[cell].At.Y, unlike[cell].At.Z)?.Piece)
                .OrderByDescending(group => group.Count()).ThenBy(group => $"{group.Key}", StringComparer.Ordinal).ToList();
            var side = owners[0].GroupBy(cell => (unlike[cell].At.X, unlike[cell].At.Z) == (cell.X, cell.Z)).MaxBy(group => group.Count())!.Select(cell => unlike[cell]).ToList();
            return new Reading(Value: patch.Count, Where: [.. side.Select(block => block.At)], Subject: owners[0].Key is { } owner ? owner : null,
                Says: $"{patch.Count} columns differ from their image, {string.Join(", ", owners.Select(group => $"{group.Count()} of {group.Key?.Stated ?? "no piece"}"))}, the first at ({side[0].At.X}, {side[0].At.Z}) without its image at ({side[0].Image.X}, {side[0].Image.Z})");
        });
    }

    internal static IEnumerable<Reading>? WithoutACopy(Space space, Subject subject, Other? against, int broken)
    {
        if (Images.Unmet(space, subject) is not { } unmet) return null;
        if (unmet.Count == 0) return [];
        var own = subject.BlocksIn(space.Record);
        var image = space.Mirror!.Image(ColumnRect.Around(own.Keys), unmet.Values.First());
        return [new(Value: unmet.Count, Where: [.. unmet.Keys.Select(cell => (cell.X, own[cell].Lowest, cell.Z))],
            Says: $"{unmet.Count} of its {Wording.Count(own.Count, "column")} without a copy, its image covers ({image.MinX}, {image.MinZ}) to ({image.LastX}, {image.LastZ})")];
    }

    internal static IEnumerable<Reading>? Stacks(Space space, Subject map, Other? against, int broken) =>
        space.World is { } world && Contents.Chests(world) is { Count: > 0 } chests
            ? chests.Select(chest => new Reading(Value: chest.Stacks, Where: [chest.At], Says: $"{chest.Stacks} item stacks",
                Subject: Subject.Region($"chest at {chest.At.X},{chest.At.Y},{chest.At.Z}")))
            : null;

    internal static IEnumerable<Reading>? Parts(Space space, Subject subject, Other? against, int broken) =>
        Contents.Parts(space, subject, against!.Word) is { } parts
            ? [new(Value: parts, Says: $"{parts} {against.Word}", Where: [.. space.Record.BlocksOf(subject.OnePiece(), against.Word)
                .SelectMany(entry => entry.Value.Courses().Select(y => (entry.Key.X, y, entry.Key.Z)))])]
            : null;

    internal static IReadOnlySet<PieceId> Paths(Space space) =>
        space.Once(nameof(Paths), () => space.Record.PiecesLaying(StampParts.Paving).Select(path => path.Id).ToHashSet());

    internal static IReadOnlyList<Column>? Line(Space space, Subject subject) =>
        Paths(space).Contains(subject.OnePiece()) ? space.Record.Listed(subject.OnePiece())?.Shape?.Centreline() : null;

    private static IReadOnlyList<Reading> Stations(Space space, Subject subject, IReadOnlyList<Column> line,
        IReadOnlyList<int?> heights, int broken, string unit, bool between = false)
    {
        var own = subject.BlocksIn(space.Record);
        var off = Enumerable.Range(0, line.Count).Where(index => Math.Abs(heights[index] ?? 0) >= broken)
            .Select(index => (Height: heights[index]!.Value, Station: Owned(index))).Where(read => read.Station is not null).ToList();
        if (off.Count == 0) return [];
        var most = off.Max(read => Math.Abs(read.Height));
        return
        [
            new(Value: most, Where: [.. off.Select(read => read.Station!.Value).Distinct().Select(cell => (cell.X, own[cell].Highest, cell.Z))],
                Says: $"{most} {unit}"),
        ];

        Column? Owned(int index) =>
            own.ContainsKey(line[index]) ? line[index]
            : between && index > 0 && own.TryGetValue(line[index - 1], out var last) && RoomAt(line[index], last.Highest + heights[index]!.Value) ? line[index - 1] : null;

        bool RoomAt(Column cell, int floor) =>
            space.World is not { } world || Cover.Above(world, cell.X, floor, cell.Z, over => !over.InTheWay).Count >= Walk.Headroom;
    }

    private static IReadOnlyDictionary<Column, int>? Ground(Space space) =>
        space is { Surface: { } surface, World: { } world } ? space.Once(nameof(GroundJoins), () => GroundJoins.Ground(world, surface)) : null;

    private static IEnumerable<Reading> Runs(Space space, IReadOnlyDictionary<Column, int> joins, int broken)
    {
        var surface = space.Surface!;
        return Columns.Of(joins.Keys).Components(Neighbours.Eight).Where(run => run.Count >= broken)
            .OrderByDescending(run => run.Count)
            .Select(run => new Reading(Value: run.Count, Where: [.. run.Select(cell => (cell.X, surface[cell] - 1, cell.Z))],
                Says: $"{run.Count} columns in one run, up to {run.Max(cell => joins[cell])} blocks high",
                Subject: Most(run.Select(cell => space.Record.BlockAt(cell.X, surface[cell] - 1, cell.Z)?.Piece))));
    }

    private static IEnumerable<Reading>? Loose(Space space, Subject map, Other carrying, bool touching)
    {
        if (space is not { World: { } world, Record: var record }) return null;
        var groups = space.Once($"{nameof(Distance.Unheld)} {carrying}", () => Distance.Unheld(world, record, block => block is { } held && Distance.Carries(record, held.Piece, carrying)));
        var unheld = space.Once($"unheld blocks {carrying}", () => groups.SelectMany(group => group.Blocks).ToHashSet());
        bool Stands(IReadOnlyList<BlockPlace> blocks, int air) => blocks.Any(block =>
            block.Y - air - 1 is >= 0 and var y && Cover.Below(world, block.X, block.Y, block.Z).Count == air
            && (BlockRead.Of(world, block.X, y, block.Z).Is(PgmStudio.Minecraft.Palette.BlockTag.Liquid)
                || (record.BlockAt(block.X, y, block.Z) is { } met && Distance.Carries(record, met.Piece, carrying) && !unheld.Contains((block.X, y, block.Z)))));
        return groups
            .Where(group => !Distance.RestsOnLiquid(world, record, group.Blocks))
            .Where(group => !OnTheWay(space, group.Blocks))
            .Where(group => group.Touches == touching && !Joined.Beside(space, map.Apart, group.Blocks[0])).OrderByDescending(group => group.Blocks.Count)
            .Select(group => (group.Blocks, Air: touching ? 0 : Cover.AirUnder(world, group.Blocks)))
            .Select(group => new Reading(false, Where: group.Blocks, Air: group.Air > 0 && Stands(group.Blocks, group.Air) ? group.Air : null,
                Says: group.Air > 0 ? $"{Wording.Count(group.Air, "block")} of air under it" : null,
                Subject: Most(group.Blocks.Select(block => record.BlockAt(block.X, block.Y, block.Z)?.Piece))));
    }

    private static bool OnTheWay(Space space, IReadOnlyList<BlockPlace> blocks)
    {
        if (space.Ground is null) return false;
        var reached = space.Once("reached places", () => space.Reached.Keys.Select(place => new BlockPlace(place.X, place.Y - 1, place.Z)).ToHashSet());
        return blocks.Any(block => reached.Contains(block) && space.Record.BlockAt(block.X, block.Y, block.Z)?.Piece.OfTheGround == true);
    }

    private static Subject? Most(IEnumerable<PieceId?> pieces) =>
        pieces.OfType<PieceId>().GroupBy(piece => piece).OrderByDescending(group => group.Count()).FirstOrDefault() is { } most ? most.Key : null;
}
