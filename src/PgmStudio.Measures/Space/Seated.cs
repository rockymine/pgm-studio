using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>One stated spawn, wool, goal or item spawner, on the ground nearest its point.</summary>
/// <param name="Id">The id the intent gives it.</param>
/// <param name="Kind">The kind of piece it is, to label it by.</param>
/// <param name="Word">What criteria ask for, <c>goal</c> for monument and core.</param>
/// <param name="Team">Whose it is.</param>
/// <param name="Role">What it is to that team.</param>
/// <param name="Image">Which symmetry image it is, 0 for the authored one.</param>
/// <param name="Seat">Where a player stands.</param>
public sealed record Seated(string Id, string Kind, string Word, string Team, PlayRole Role, int Image, WalkPlace Seat)
{
    /// <summary>The blocks a way reaches for, or null where the way goes to <see cref="Seat"/> itself.</summary>
    public IReadOnlyList<BlockPlace>? Reached { get; init; }

    /// <summary>The places a way to it may end at: the seat, or each place that reaches a block of it.</summary>
    public IReadOnlyList<WalkPlace> Ends(Space space) => Reached is { } blocks ? Reaching(space, blocks) ?? [Seat] : [Seat];

    /// <summary>Each place from which a player reaches one of <paramref name="blocks"/>, or null where the map has no built ground.</summary>
    public static IReadOnlyList<WalkPlace>? Reaching(Space space, IReadOnlyList<BlockPlace> blocks)
    {
        if (space is not { World: { } world, Ground: { BlocksPerCell: 1 } ground }) return null;
        var round = ColumnRect.Around([.. blocks.Select(block => new Column(block.X, block.Z))]).Grown((int)Player.Reach + 1);
        var stops = Sightline.StopsHand(world);
        return [.. from cell in round.CellsAlongZ()
                   where ground.Stacks.ContainsKey(cell)
                   from place in ground.Stacks[cell]
                   let eye = Sight.EyeAt(place.X, place.Y, place.Z)
                   where blocks.Any(block => Sight.Touches(eye, block, stops))
                   select place];
    }

    /// <summary>The blocks of <paramref name="body"/> a way reaches for, or null where it holds none.</summary>
    public static IReadOnlyList<BlockPlace>? BlocksOf(Space space, Subject body) =>
        body.BlocksIn(space.Record) is { Count: > 0 } held
            ? [.. from column in held
                  from course in Enumerable.Range(column.Value.Lowest, column.Value.Highest - column.Value.Lowest + 1)
                  where column.Value.Contains(course)
                  select new BlockPlace(column.Key.X, course, column.Key.Z)]
            : null;

    /// <summary>Whether the ways that cover the ground and the board's distances take it.</summary>
    public bool Covers { get; init; } = true;

    private const string Goal = "goal";

    private static readonly Dictionary<string, string> Kinds = new()
    {
        ["spawn"] = PieceKinds.Spawn, ["wool"] = PieceKinds.WoolRoom, ["monument"] = PieceKinds.Destroyable, ["core"] = PieceKinds.Core,
        ["hill"] = PieceKinds.ControlPoint, ["flag"] = PieceKinds.FlagPost, ["score box"] = PieceKinds.ScoreBox, ["spawner"] = PieceKinds.Spawner,
    };

    /// <summary>The words a way may name a place by.</summary>
    public static IReadOnlyList<string> Words { get; } = [.. Kinds.Keys, Goal];

    /// <summary>Whether it is what <paramref name="word"/> of <see cref="Words"/> names.</summary>
    public bool Answers(string word) => Kinds.TryGetValue(word, out var kind) ? Word == kind || Kind == kind : word == Goal && Word == PlayRegions.Goal;

    /// <summary>Whether <paramref name="piece"/> is the ground.</summary>
    public static bool IsGround(PieceId piece) => piece.Kind == PieceKinds.Ground;

    /// <summary>Whether <paramref name="team"/> is its team.</summary>
    public bool Of(string team) => string.Equals(Team, team, StringComparison.OrdinalIgnoreCase);

    /// <summary>Everything of <paramref name="space"/> stated beside the ground, whether or not it is built.</summary>
    public static IReadOnlyList<Seated> All(Space space) => space.Once(nameof(Seated), () => (IReadOnlyList<Seated>)
    [
        .. from place in space.Stated.Spawns.Select(spawn => (spawn.Id, spawn.Stamp, Word: PieceKinds.Spawn, spawn.Team, Role: PlayRole.Start, At: space.Standing!.PointOf(spawn), Body: (Subject?)null))
               .Concat((space.Stated.Wools ?? []).Select(wool => (wool.Id, wool.Stamp, Word: PieceKinds.WoolRoom, Team: wool.Owner, Role: PlayRole.Goal, At: space.Standing!.PointOf(wool), Body: (Subject?)null)))
               .Concat((space.Stated.Destroyables ?? []).Select(goal => (goal.Id, goal.Stamp, Word: PlayRegions.Goal, Team: goal.Owner, Role: PlayRole.Goal, At: goal.Anchor, Body: (Subject?)new Subject(goal.Stamp, StampParts.Body))))
               .Concat((space.Stated.Cores ?? []).Select(core => (core.Id, core.Stamp, Word: PlayRegions.Goal, Team: core.Owner, Role: PlayRole.Goal, At: core.Anchor, Body: (Subject?)new Subject(core.Stamp, StampParts.Casing))))
               .Concat((space.Stated.ControlPoints ?? []).Select(point => (point.Id, point.Stamp, Word: PieceKinds.ControlPoint, Team: "", Role: PlayRole.Goal, At: point.Anchor, Body: (Subject?)null)))
               .Concat((space.Stated.Flags ?? []).SelectMany(flag => flag.Posts.Select(post => (Id: "", post.Stamp, Word: PieceKinds.FlagPost, flag.Team, Role: PlayRole.Goal, post.At, Body: (Subject?)null))))
               .Concat((space.Stated.ScoreBoxes ?? []).Select(score => (Id: "", score.Stamp, Word: PieceKinds.ScoreBox, score.Team, Role: PlayRole.Score,
                   At: new Pt(score.Box.Footprint.CentreX, score.Box.MinY, score.Box.Footprint.CentreZ), Body: (Subject?)null)))
               .Concat((space.Stated.Spawners ?? []).Select((spawner, index) => (Id: spawner.Id, Stamp: new PieceId(PieceKinds.Spawner, spawner.Id is { Length: > 0 } id ? id : $"{index}", 0),
                   Word: PieceKinds.Spawner, Team: "", Role: PlayRole.Goal, At: new Pt(spawner.X, space.Standing!.DropOf(spawner, index), spawner.Z), Body: (Subject?)null)))
           let seat = space.SeatNear(place.At)
           where seat is not null
           select new Seated(string.IsNullOrEmpty(place.Id) ? place.Stamp.Unit : place.Id, place.Stamp.Kind, place.Word, place.Team, place.Role, place.Stamp.Image, seat.Value)
           {
               Covers = place.Word != PieceKinds.Spawner,
               Reached = place.Body is { } body ? BlocksOf(space, body) : null,
           },
        .. from delivery in space.Deliveries
           where delivery.Seat is not null && delivery.Subject.Piece is not null
           let piece = delivery.Subject.Piece!.Value
           select new Seated(piece.Unit, piece.Kind, delivery.Word, delivery.Team, delivery.Role, piece.Image, delivery.Seat!.Value) { Covers = false, Reached = delivery.Blocks },
    ]);
}
