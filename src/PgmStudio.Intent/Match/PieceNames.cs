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
            Spawns = Named(intent.Spawns, PieceKinds.Spawn, spawn => spawn.Id, spawn => spawn.Stamp, (spawn, id) => spawn with { Stamp = id }),
            Wools = intent.Wools is { } wools ? Named(wools, PieceKinds.WoolRoom, wool => wool.Id, wool => wool.Stamp, (wool, id) => wool with { Stamp = id }) : null,
            Destroyables = intent.Destroyables is { } goals
                ? Named(goals, PieceKinds.Destroyable, goal => goal.Id, goal => goal.Stamp, (goal, id) => goal with { Stamp = id }) : null,
            Cores = intent.Cores is { } cores ? Named(cores, PieceKinds.Core, core => core.Id, core => core.Stamp, (core, id) => core with { Stamp = id }) : null,
            ControlPoints = intent.ControlPoints is { } points ? Assign(points) : null,
            Flags = intent.Flags?.Select((flag, f) => flag with
            {
                Posts = [.. flag.Posts.Select((post, i) => post with { Stamp = posts.Own(post.Stamp, $"{f}-{i}") })],
            }).ToList(),
            ScoreBoxes = intent.ScoreBoxes is { } boxes ? Named(boxes, PieceKinds.ScoreBox, _ => "", box => box.Stamp, (box, id) => box with { Stamp = id }) : null,
            Structures = intent.Structures is { } structures ? structures with
            {
                RedstoneLines = Named(structures.RedstoneLines, PieceKinds.RedstoneLine, _ => "", line => line.Stamp, (line, id) => line with { Stamp = id }),
                IronCubes = Named(structures.IronCubes, PieceKinds.IronCube, cube => cube.Id, cube => cube.Stamp, (cube, id) => cube with { Stamp = id }),
                Walls = Named(structures.Walls, PieceKinds.Wall, wall => wall.Id, wall => wall.Stamp, (wall, id) => wall with { Stamp = id }),
                Chests = Named(structures.Chests, PieceKinds.Chest, chest => chest.Id, chest => chest.Stamp, (chest, id) => chest with { Stamp = id }),
            } : null,
        };
    }

    /// <summary>The control points, each under an id of its own.</summary>
    public static List<ControlPointIntent> Assign(List<ControlPointIntent> points) =>
        Named(points, PieceKinds.ControlPoint, point => point.Id, point => point.Stamp, (point, id) => point with { Stamp = id });

    /// <summary>Every name the pieces <paramref name="asked"/> names go by, those names among them.</summary>
    /// <param name="intent">The intent as stored.</param>
    /// <param name="asked">Ids as the author gave or the build log holds them.</param>
    public static IReadOnlyList<PieceWord> Called(MapIntent intent, IReadOnlyList<PieceWord> asked)
    {
        var pieces = Both(intent.Played()).Where(piece => piece.Id.Length > 0).ToList();
        var words = asked.Select(word => OneSide(word, pieces)).ToList();
        return
        [
            .. words,
            .. pieces.Select(piece => Logged(piece.Log).Prepend(OneSide(new PieceWord(piece.Log.Kind, piece.Id, null), pieces)).ToList())
                .Where(names => words.Any(word => names.Any(word.Meets))).SelectMany(names => names),
        ];
    }

    private static PieceWord OneSide(PieceWord word, IReadOnlyList<(string Id, PieceId Log)> pieces) =>
        word.Image is null && pieces.FirstOrDefault(piece => piece.Id == word.Unit && piece.Log.Unit == word.Unit
            && (word.Kind is null || word.Kind == piece.Log.Kind)) is { Id: not null } own
            ? word with { Image = own.Log.Image }
            : word;

    private static IEnumerable<PieceWord> Logged(PieceId stated)
    {
        yield return PieceWord.Of(stated.ToString());
        if (Pads.GetValueOrDefault(stated.Kind) is { } pad) yield return new PieceWord(pad, stated.Unit, stated.Image);
        yield return new PieceWord(null, $"{stated.Kind}:{stated.Unit}", stated.Image);
    }

    private static readonly IReadOnlyDictionary<string, string> Pads =
        new Dictionary<string, string> { [PieceKinds.Spawn] = PieceKinds.SpawnPoint, [PieceKinds.WoolRoom] = PieceKinds.WoolSpawn };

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
        .. IntentNaming.Flags(intent).SelectMany(flag => flag.Flag.Posts.Select(post => (flag.Id, post.Stamp))),
    ];

    private static List<T> Named<T>(List<T> pieces, string kind, Func<T, string?> authored, Func<T, PieceId> stated, Func<T, PieceId, T> named)
    {
        var names = new Names(kind);
        return [.. pieces.Select((piece, index) => named(piece, names.Own(stated(piece), authored(piece) is { Length: > 0 } id ? id : index.ToString(CultureInfo.InvariantCulture))))];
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
