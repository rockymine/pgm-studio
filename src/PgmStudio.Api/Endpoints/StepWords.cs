using PgmStudio.Build.Reading;
using System.Globalization;
using PgmStudio.Build.Masks;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Api.Endpoints;

/// <summary>Which pieces <c>piece=</c> names.</summary>
/// <param name="Said">The words as the answer repeats them, with other names.</param>
/// <param name="Kinds">The whole kinds and house uses named.</param>
/// <param name="Names">Every name of each piece named, one list for each word.</param>
/// <param name="Runs">The runs of a fix named, as <c>fix:corners #2</c>.</param>
/// <param name="Copies">The names of the words that state one copy.</param>
internal sealed record PieceAsk(string Said, IReadOnlyList<string> Kinds, IReadOnlyList<IReadOnlyList<PieceWord>> Names,
    IReadOnlySet<string> Runs, IReadOnlyList<PieceWord> Copies)
{
    /// <summary>Whether <paramref name="piece"/> is one of the pieces named, read from <paramref name="record"/>.</summary>
    public bool Means(PieceId piece, WorldProvenance record) =>
        Kinds.Any(kind => record.Is(piece, kind)) || Names.Any(names => names.Any(PieceWord.Of(piece.ToString()).Meets));

    /// <summary>Whether <paramref name="step"/> is a step of a piece named, read from <paramref name="record"/>.</summary>
    public bool Takes(BuildStep step, WorldProvenance record) =>
        Means(step.Piece, record) || (step.Move is { } run && Runs.Contains(run));
}

/// <summary>The words that narrow a read by what the build record holds.</summary>
/// <param name="Pieces">The pieces of <c>piece=</c>, or null.</param>
/// <param name="Stages">The stages of <c>stage=</c>, or null.</param>
/// <param name="After">The steps left out, up to the one <c>from=</c> names.</param>
/// <param name="Through">The last step <c>to=</c> allows, or null.</param>
/// <param name="Box">The volume of <c>box=</c>, or null.</param>
/// <param name="Masks">The masks of <c>masks=</c>, empty where none.</param>
internal sealed record StepWords(PieceAsk? Pieces, IReadOnlySet<string>? Stages, int After, int? Through, BlockCuboid? Box, IReadOnlyList<Mask> Masks)
{
    private const int ListedPieces = 40;

    /// <summary>The words as the schema publishes them.</summary>
    public static readonly QueryWord[] Words =
    [
        new("piece", "Only these pieces, several with a comma: a piece with its copies as `carve:adit`, one copy as `carve:adit#1`, "
            + "the id the author gave as `kiosk`, one run of a fix as `fix:corners #2`, a whole kind as `fix` or `house,tree`, or the use of a house as `spawn`."),
        new("stage", "Only these stages of the build, several with a comma: " + string.Join(", ", BuildStages.All.Select(word => $"`{word}`"))
            + ". A finding is in the stage that brought it in, and one about the whole map is in none."),
        new("from", "Leave out every step up to and with this one: a name `?stage=` takes, or a number from the record's first column. A finding with no step is left out."),
        new("to", "Only the steps up to and with this one, named as `from` is."),
        new("box", "Only what holds a block in a volume, as `x0,y0,z0,x1,y1,z1` with the far corner one past the last block."),
        new("masks", "Only what holds a block every mask holds for, stated as the `masks` of a paint rule, a JSON list: "
            + "`[{\"kind\":\"slope\",\"from\":50},{\"kind\":\"depth\",\"to\":1}]`."),
    ];

    /// <summary>The words of the request, or null where one was refused and answered.</summary>
    /// <param name="http">The request.</param>
    /// <param name="intent">What the map is played for, asked only for a piece.</param>
    /// <param name="record">The build record, or null where nothing is built.</param>
    /// <param name="stages">Steps each <c>stage=</c> name of a world read covers.</param>
    /// <param name="stageNames">Those names.</param>
    /// <param name="layoutJson">The layout whose ids a mask names.</param>
    /// <param name="refusesUnknown">Whether a piece the record does not hold is refused.</param>
    /// <param name="ct">Cancels the answer.</param>
    public static async Task<StepWords?> ReadAsync(HttpContext http, Func<Task<MapIntent>> intent, WorldProvenance? record,
        Lazy<IReadOnlyDictionary<string, int>> stages, IReadOnlyList<string> stageNames, string? layoutJson, bool refusesUnknown, CancellationToken ct)
    {
        var (piece, stage, from, to, box) = (FindingQuery.Stated(http, "piece"), FindingQuery.Stated(http, "stage"),
            FindingQuery.Stated(http, "from"), FindingQuery.Stated(http, "to"), FindingQuery.Stated(http, "box"));

        PieceAsk? pieces = null;
        if (piece is not null)
        {
            var (kinds, wanted, runs, meant, copies) = (new List<string>(), new List<IReadOnlyList<PieceWord>>(),
                new HashSet<string>(StringComparer.Ordinal), new List<string>(), new List<PieceWord>());
            if (!Listed(piece).Any())
                return await Refuse("no piece named", $"`piece={piece}` names no piece.{(record is null ? "" : $" {Vocabulary(record)}")}", "piece");
            var played = await intent();
            foreach (var word in Listed(piece))
            {
                if (word.StartsWith(PieceKinds.Fix + ":", StringComparison.Ordinal) && word.Contains(" #", StringComparison.Ordinal)
                    && stageNames.Contains(word)) { runs.Add(word); meant.Add(word); continue; }
                if (PieceKinds.All.Contains(word)) { kinds.Add(word); meant.Add(word); continue; }
                var names = PieceNames.Called(played, [PieceWord.Of(word)]);
                if (refusesUnknown && record is not null && !Exists(names, record, stageNames) && names.Count == 1)
                    return await Refuse("no such piece", $"the map has no piece '{word}'. {Vocabulary(record)}", "piece");
                wanted.Add(names);
                meant.Add(record is null ? word : Meant(word, names, record));
                if (word.Contains('#', StringComparison.Ordinal)) copies.AddRange(names);
            }
            pieces = new PieceAsk(string.Join(",", meant), kinds, wanted, runs, copies);
        }

        HashSet<string>? asked = null;
        if (stage is not null)
        {
            asked = [.. Listed(stage)];
            if (asked.Count == 0 || asked.Any(word => !BuildStages.All.Contains(word)))
                return await Refuse("no such stage", $"`stage={stage}` is not a list of {string.Join(", ", BuildStages.All)}", "stage");
        }

        var after = 0;
        int? through = null;
        foreach (var (word, stated) in (ReadOnlySpan<(string, string?)>)[("from", from), ("to", to)])
        {
            if (stated is null) continue;
            int position;
            if (int.TryParse(stated, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            {
                if (record is not null && number > record.Steps.Count)
                    return await Refuse("no such step", $"the record has {record.Steps.Count} steps, so `{word}={stated}` names none", word);
                position = number;
            }
            else if (record is null)
                return await Refuse("no such step", $"the map has no build record to name '{stated}' in", word);
            else if (!stageNames.Contains(stated) || !stages.Value.TryGetValue(stated, out position))
                return await Refuse("no such step", $"'{stated}' is not a step: state a number up to {record.Steps.Count} or one of "
                    + string.Join(", ", stageNames), word);
            if (word == "from") after = position;
            else through = position;
        }
        if (through < after)
            return await Refuse("steps out of order", $"`from={from}` comes after `to={to}` in the record", "from");

        BlockCuboid? within = null;
        if (box is not null)
        {
            if (!BlockCuboid.TryParse(box, out var parsed))
                return await Refuse("unreadable box", $"the request's `box` '{box}' is not six whole numbers x0,y0,z0,x1,y1,z1", "box");
            if (parsed.Width == 0 || parsed.Height == 0 || parsed.Depth == 0)
                return await Refuse("box without a block", $"the request's `box` '{box}' holds no block: the last corner lies one past "
                    + "the last block, so one block at x,y,z is x,y,z,x+1,y+1,z+1", "box");
            within = parsed;
        }

        IReadOnlyList<Mask> masks = [];
        if (FindingQuery.Stated(http, "masks") is { } list)
        {
            var (read, wrong) = PaintRuleReader.Asked(list, layoutJson ?? "{}");
            if (wrong.Count > 0) return await Refuse("unreadable masks", string.Join("; ", wrong), "masks");
            masks = read;
        }

        return new StepWords(pieces, asked, after, through, within, masks);

        async Task<StepWords?> Refuse(string title, string message, string field)
        {
            await Refusals.UnreadableAsync(http, title, message, ct, field: field);
            return null;
        }
    }

    /// <summary>The words of a comma list.</summary>
    public static IEnumerable<string> Listed(string words) => words.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    private static string Meant(string word, IReadOnlyList<PieceWord> names, WorldProvenance record)
    {
        var ids = Known(record).Where(id => names.Any(PieceWord.Of(id.ToString()).Meets)).Select(id => id.ToString()).Order(StringComparer.Ordinal).ToList();
        return names.Count == 1 || ids.Count == 0 ? word : $"{word} ({string.Join(", ", ids)})";
    }

    private static bool Exists(IReadOnlyList<PieceWord> names, WorldProvenance record, IReadOnlyList<string> stageNames) =>
        Known(record).Any(id => names.Any(PieceWord.Of(id.ToString()).Meets))
        || names.Any(name => name.Kind is { } kind && stageNames.Contains($"{kind}:{name.Unit}"));

    private static IEnumerable<PieceId> Known(WorldProvenance record) =>
        record.Steps.Select(step => step.Piece).Concat(record.Pieces.Select(piece => piece.Id)).Distinct();

    private static string Vocabulary(WorldProvenance record)
    {
        var pieces = Known(record).Select(id => $"{id.Kind}:{id.Unit}").Distinct().Order(StringComparer.Ordinal).ToList();
        var listed = string.Join(", ", pieces.Take(ListedPieces));
        var more = pieces.Count > ListedPieces ? $" and {pieces.Count - ListedPieces} more" : "";
        var kinds = string.Join(", ", Known(record).Select(id => id.Kind).Distinct().Order(StringComparer.Ordinal));
        return $"Its kinds are {kinds}, its pieces {listed}{more}";
    }
}
