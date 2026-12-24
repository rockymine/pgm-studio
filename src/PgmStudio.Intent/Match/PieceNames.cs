using System.Globalization;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Intent;

/// <summary>Gives every piece of an intent the id it has in the build log.</summary>
public static class PieceNames
{
    /// <summary>The intent with every piece under an id of its own: a missing or repeated one numbered.</summary>
    public static MapIntent Assign(MapIntent intent)
    {
        var posts = new Names(PieceKinds.FlagPost);
        return intent with
        {
            Spawns = Named(intent.Spawns, PieceKinds.Spawn, spawn => spawn.Stamp, (spawn, id) => spawn with { Stamp = id }),
            Wools = intent.Wools is { } wools ? Named(wools, PieceKinds.WoolRoom, wool => wool.Stamp, (wool, id) => wool with { Stamp = id }) : null,
            Destroyables = intent.Destroyables is { } goals
                ? Named(goals, PieceKinds.Destroyable, goal => goal.Stamp, (goal, id) => goal with { Stamp = id }) : null,
            Cores = intent.Cores is { } cores ? Named(cores, PieceKinds.Core, core => core.Stamp, (core, id) => core with { Stamp = id }) : null,
            ControlPoints = intent.ControlPoints is { } points ? Assign(points) : null,
            Flags = intent.Flags?.Select((flag, f) => flag with
            {
                Posts = [.. flag.Posts.Select((post, i) => post with { Stamp = posts.Own(post.Stamp, $"{f}-{i}") })],
            }).ToList(),
            ScoreBoxes = intent.ScoreBoxes is { } boxes ? Named(boxes, PieceKinds.ScoreBox, box => box.Stamp, (box, id) => box with { Stamp = id }) : null,
            Structures = intent.Structures is { } structures ? structures with
            {
                RedstoneLines = Named(structures.RedstoneLines, PieceKinds.RedstoneLine, line => line.Stamp, (line, id) => line with { Stamp = id }),
                IronCubes = Named(structures.IronCubes, PieceKinds.IronCube, cube => cube.Stamp, (cube, id) => cube with { Stamp = id }),
                Walls = Named(structures.Walls, PieceKinds.Wall, wall => wall.Stamp, (wall, id) => wall with { Stamp = id }),
                Chests = Named(structures.Chests, PieceKinds.Chest, chest => chest.Stamp, (chest, id) => chest with { Stamp = id }),
            } : null,
        };
    }

    /// <summary>The control points, each under an id of its own.</summary>
    public static List<ControlPointIntent> Assign(List<ControlPointIntent> points) =>
        Named(points, PieceKinds.ControlPoint, point => point.Stamp, (point, id) => point with { Stamp = id });

    /// <summary>Every name the pieces <paramref name="asked"/> names go by, those names among them.</summary>
    /// <param name="intent">The intent as stored.</param>
    /// <param name="asked">Ids as the author gave them or as the build log holds them.</param>
    public static IReadOnlyList<PieceWord> Called(MapIntent intent, IReadOnlyList<PieceWord> asked) =>
    [
        .. asked,
        .. Both(PlayIds.Assign(Assign(SymmetryExpander.Expand(intent)))).Where(piece => piece.Id.Length > 0)
            .Select(piece => (Given: new PieceWord(piece.Log.Kind, piece.Id, null), Logged: PieceWord.Of(piece.Log.ToString())))
            .Where(piece => asked.Any(word => word.Meets(piece.Given) || word.Meets(piece.Logged)))
            .SelectMany(piece => new[] { piece.Given, piece.Logged }),
    ];

    private static IEnumerable<(string Id, PieceId Log)> Both(MapIntent intent) =>
    [
        .. intent.Spawns.Select(spawn => (spawn.Id, spawn.Stamp)),
        .. (intent.Wools ?? []).Select(wool => (wool.Id, wool.Stamp)),
        .. (intent.Destroyables ?? []).Select(goal => (goal.Id, goal.Stamp)),
        .. (intent.Cores ?? []).Select(core => (core.Id, core.Stamp)),
        .. (intent.ControlPoints ?? []).Select(point => (point.Id, point.Stamp)),
        .. (intent.Structures?.IronCubes ?? []).Select(cube => (cube.Id, cube.Stamp)),
        .. (intent.Structures?.Walls ?? []).Select(wall => (wall.Id, wall.Stamp)),
        .. (intent.Structures?.Chests ?? []).Select(chest => (chest.Id, chest.Stamp)),
    ];

    private static List<T> Named<T>(List<T> pieces, string kind, Func<T, PieceId> stated, Func<T, PieceId, T> named)
    {
        var names = new Names(kind);
        return [.. pieces.Select((piece, index) => named(piece, names.Own(stated(piece), index.ToString(CultureInfo.InvariantCulture))))];
    }

    private sealed class Names(string kind)
    {
        private readonly HashSet<PieceId> _taken = [];

        public PieceId Own(PieceId stated, string position)
        {
            var id = string.IsNullOrEmpty(stated.Kind) ? new PieceId(kind, position, 0) : stated;
            var own = id;
            for (var number = 2; !_taken.Add(own); number++) own = id with { Unit = $"{id.Unit}-{number}" };
            return own;
        }
    }
}
