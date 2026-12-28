using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>A piece taken out of a build with its copies, to be read at other places, no walk among them.</summary>
public sealed class MovedPiece
{
    private readonly Space _space;
    private readonly WorldProvenance _without;
    private readonly VoxelWorld? _world;
    private readonly IReadOnlyList<Standing> _images;

    private MovedPiece(Space space, IReadOnlyList<Piece> images)
    {
        _space = space;
        var (record, drawn) = (space.Record, images[0].Placement.Frame.Turn.Inverse());
        var finished = record.Before == record;
        _images = [.. images.Select(image => (Piece: image, Laid: record.BlocksOf(image.Id))).Select(image => new Standing(image.Piece, drawn.Then(image.Piece.Placement.Frame.Turn),
            [.. record.Steps.Where(step => step.Piece == image.Piece.Id && step.Laid.Count > 0)], image.Laid, Foot(image.Laid),
            finished && space.World is { } world ? BlockRead.Among(world, Blocks(image.Laid), _ => true) : []))];
        _without = finished ? record.With([], [.. _images.Select(image => new BuildStep(record.Stage, BuildOperations.Place, image.Piece.Id) { Removed = [new StepPart(null, image.Laid)] })]) : record.Before;
        _world = finished ? space.World?.With(Blocks(_images.SelectMany(image => image.Laid)).Select(at => (at, 0, 0))) : space.World;
        Kept = _images.Sum(image => Meeting(image.Steps));
    }

    private int Kept { get; }

    /// <summary>The drawn piece.</summary>
    public Piece Drawn => _images[0].Piece;

    /// <summary>The piece and its copies.</summary>
    public IEnumerable<Piece> Images => _images.Select(image => image.Piece);

    /// <summary>The piece <paramref name="piece"/> is a copy of, or null where its document states no point or game pieces laid it.</summary>
    public static MovedPiece? Of(Space space, PieceId piece)
    {
        if (Array.IndexOf(PieceKinds.AtAPoint, piece.Kind) < 0) return null;
        var images = space.Record.Pieces.Concat(space.Record.Before.Pieces).Where(listed => listed.Id.At(0) == piece.At(0)).DistinctBy(listed => listed.Id).OrderBy(listed => listed.Id.Image).ToList();
        return images is not [{ Id.Image: 0 }, ..] || images.Any(image => space.Record.BlocksOf(image.Id).Count == 0)
            || space.Record.Steps.Any(step => step.Piece.At(0) == piece.At(0) && step.Stage == BuildStages.GamePieces) ? null : new MovedPiece(space, images);
    }

    /// <summary>The build with the piece <paramref name="by"/> away, or null off the ground or in more blocks than now.</summary>
    public Space? At(Column by) => Shifted(by, (image, to) => Rise(image.Foot, image.Laid.Values.Min(courses => courses.Lowest), to));

    /// <summary>The build with the piece <paramref name="blocks"/> lower where it stands, or null in more blocks than now.</summary>
    public Space? Lowered(int blocks) => Shifted(default, (image, _) => image.Laid.Values.Min(courses => courses.Lowest) >= blocks ? -blocks : null);

    private Space? Shifted(Column by, Func<Standing, Column, int?> rise)
    {
        var moved = new List<(Piece Piece, BuildStep Step)>();
        var blocks = new List<(BlockPlace At, int Id, int Data)>();
        foreach (var image in _images)
        {
            var (piece, turn, steps, _, _, held) = image;
            Column to = turn.Direction(by.X, by.Z);
            if (rise(image, to) is not { } up) return null;
            moved.AddRange(steps.Select(step => (piece with { Placement = piece.Placement with { Frame = piece.Placement.Frame with { Origin = piece.Placement.Frame.Origin.Shifted(to.X, to.Z) } } }, step.Moved(to, up))));
            blocks.AddRange(from block in held
                            let stands = block.At.Column.Shifted(to.X, to.Z)
                            where block.At.Y + up is >= 0 and < VoxelWorld.MaxHeight
                            select (new BlockPlace(stands.X, block.At.Y + up, stands.Z), block.Id, block.Data));
        }
        return Meeting(moved.Select(image => image.Step)) > Kept ? null
            : _space with { Record = _without.With(moved), World = blocks.Count == 0 ? _world : _world!.With(blocks), Ground = null };
    }

    private int? Rise(IReadOnlyList<Column> foot, int lowest, Column by)
    {
        if (_space.Surface is not { } surface || foot.All(column => surface.TryGetValue(column, out var ground) && lowest > ground)) return 0;
        var (from, to) = (int.MaxValue, int.MaxValue);
        foreach (var column in foot)
        {
            if (!surface.TryGetValue(column.Shifted(by.X, by.Z), out var there)) return null;
            to = Math.Min(to, there);
            from = Math.Min(from, surface.GetValueOrDefault(column, there));
        }
        return to - from;
    }

    private static IReadOnlyList<Column> Foot(IReadOnlyDictionary<Column, CourseSet> laid)
    {
        var lowest = laid.Count == 0 ? 0 : laid.Values.Min(courses => courses.Lowest);
        return [.. laid.Where(column => column.Value.Contains(lowest)).Select(column => column.Key)];
    }

    private int Meeting(IEnumerable<BuildStep> steps) =>
        steps.SelectMany(step => step.Laid).SelectMany(part => part.Columns)
            .Sum(column => _without.StackAt(column.Key.X, column.Key.Z).Sum(held => held.Courses.Intersect(column.Value).Count));

    private static IEnumerable<BlockPlace> Blocks(IEnumerable<KeyValuePair<Column, CourseSet>> laid) =>
        laid.SelectMany(column => column.Value.Courses().Select(y => new BlockPlace(column.Key.X, y, column.Key.Z)));

    private sealed record Standing(Piece Piece, Turn Turn, IReadOnlyList<BuildStep> Steps, IReadOnlyDictionary<Column, CourseSet> Laid, IReadOnlyList<Column> Foot, IReadOnlyList<BlockRead> Held);
}
