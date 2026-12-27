using PgmStudio.Build.Masks;
using System.Globalization;
using PgmStudio.Build.Builder;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Api.Services;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Render.Isometric;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Api.Endpoints;

/// <summary>The words that narrow the read of a build record.</summary>
/// <param name="Stated">The words as the request stated them, empty where it stated none.</param>
/// <param name="Keeps">Which steps <c>piece=</c> asks about, or null.</param>
/// <param name="Did">The <see cref="StepBlocks"/> words asked for, or null for all.</param>
/// <param name="Box">The volume of <c>box=</c>, or null.</param>
/// <param name="After">The position <c>from=</c> states.</param>
/// <param name="Through">The position <c>to=</c> states, or null.</param>
/// <param name="Json">Whether the answer is asked as JSON.</param>
/// <param name="Masks">The masks of <c>masks=</c>, empty where none.</param>
/// <param name="Picture">How the picture is drawn, or null where none is asked.</param>
internal sealed record RecordQuery(string Stated, Func<BuildStep, bool>? Keeps, IReadOnlySet<string>? Did, BlockCuboid? Box,
    int After, int? Through, bool Json, PictureAsk? Picture, IReadOnlyList<Mask> Masks)
{
    private const int ListedPieces = 40;

    /// <summary>The words as the schema publishes them.</summary>
    public static readonly QueryWord[] Words =
    [
        new("piece", "List only the steps of these pieces, several with a comma: a piece with its copies as `carve:adit`, one copy as "
            + "`carve:adit#1`, one run of a fix as `fix:corners #2`, a whole kind as `fix` or `house,tree`, or the use of a house as `spawn`."),
        new("did", "List only what a step did to blocks, several with a comma: " + string.Join(", ", StepBlocks.All.Select(word => $"`{word}`"))
            + ". A removed block counts only where one stood. `stands`, asked alone, is what the steps asked still hold after `to`."),
        new("masks", "Keep only the blocks every mask holds for, stated as the `masks` of a paint rule, a JSON list: "
            + "`[{\"kind\":\"slope\",\"from\":50},{\"kind\":\"depth\",\"to\":1}]`. A mask looks at the world right after a step that laid "
            + "or painted, right before one that removed, and after `to` for `stands`."),
        new("from", "Leave out every step up to and with this one: a name `?stage=` takes, or a number from the first column."),
        new("to", "List the steps up to and with this one, named as `from` is."),
        new("box", "List only the blocks in a volume, as `x0,y0,z0,x1,y1,z1` with the far corner one past the last block."),
        new("format", "`json` answers the steps in the shape of `provenance.json`, `png` their blocks as cubes with a legend, "
            + "leaving out one the answer's steps lay and then take away; absent and `text` answer a table.", ["text", "json", "png"]),
        new("tone", "With `png`, what gives a block its colour, the last step that touched it deciding. Absent colours by `did` where "
            + "the answer holds one kind of piece and by `kind` where it holds several.", [.. RecordPicture.Tones]),
        BoardIsometricEndpoint.Corner,
        BoardIsometricEndpoint.Cube,
        new("upside", "With `png`, draw it upside down, so that a floor is seen.", Value: QueryValue.Flag),
    ];

    /// <summary>Whether any word narrows the record.</summary>
    public bool Narrows => Keeps is not null || Did is not null || Box is not null || After > 0 || Through is not null || Masks.Count > 0;

    /// <summary>Whether the question asks what stands.</summary>
    public bool Stands => Did?.Contains(StepBlocks.Stands) == true;

    /// <summary>The words of the request, or null where it was refused and answered.</summary>
    /// <param name="http">The request.</param>
    /// <param name="intent">What the map is played for.</param>
    /// <param name="record">The build record asked.</param>
    /// <param name="stages">The names of the steps, built when named.</param>
    /// <param name="stageNames">The names <c>stage=</c> takes here.</param>
    /// <param name="layoutJson">The layout whose ids a mask names.</param>
    /// <param name="ct">Cancels the answer.</param>
    public static async Task<RecordQuery?> ReadAsync(HttpContext http, MapIntent intent, WorldProvenance record,
        Lazy<IReadOnlyDictionary<string, int>> stages, IReadOnlyList<string> stageNames, string layoutJson, CancellationToken ct)
    {
        var (piece, did, from, to, box, format) = (FindingQuery.Stated(http, "piece"), FindingQuery.Stated(http, "did"), FindingQuery.Stated(http, "from"), FindingQuery.Stated(http, "to"),
            FindingQuery.Stated(http, "box"), FindingQuery.Stated(http, "format"));

        if (format is not null && format is not (TextAnswer.Text or "json" or "png"))
            return await Refuse("no such format", $"the format '{format}' is not one of text, json, png", "format");

        var (tone, corner, scale, upside) = (FindingQuery.Stated(http, "tone"), FindingQuery.Stated(http, "corner"),
            FindingQuery.Stated(http, "scale"), FindingQuery.Stated(http, "upside"));
        if (tone is not null && !RecordPicture.Tones.Contains(tone))
            return await Refuse("no such tone", $"the tone '{tone}' is not one of {string.Join(", ", RecordPicture.Tones)}", "tone");
        var quarter = 0;
        if (corner is not null)
        {
            quarter = BoardIsometric.Corners.TakeWhile(name => !name.Equals(corner, StringComparison.OrdinalIgnoreCase)).Count();
            if (quarter == BoardIsometric.Corners.Count)
                return await Refuse("no such corner", $"the corner '{corner}' is not one of {string.Join(", ", BoardIsometric.Corners)}", "corner");
        }
        var cube = 3;
        if (scale is not null && !int.TryParse(scale, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out cube))
            return await Refuse("unreadable scale", $"the request's `scale` '{scale}' is not a whole number", "scale");
        var turned = false;
        if (upside is not null && !bool.TryParse(upside, out turned))
            return await Refuse("unreadable upside", $"the request's `upside` '{upside}' is not true or false", "upside");

        Func<BuildStep, bool>? asked = null;
        var meant = new List<string>();
        var copies = new List<PieceWord>();
        if (piece is not null)
        {
            var wanted = new List<IReadOnlyList<PieceWord>>();
            var kinds = new List<string>();
            var runs = new HashSet<string>(StringComparer.Ordinal);
            if (!Listed(piece).Any())
                return await Refuse("no piece named", $"`piece={piece}` names no piece. {Vocabulary(record)}", "piece");
            foreach (var word in Listed(piece))
            {
                if (word.StartsWith(PieceKinds.Fix + ":", StringComparison.Ordinal) && word.Contains(" #", StringComparison.Ordinal)
                    && stageNames.Contains(word)) { runs.Add(word); meant.Add(word); continue; }
                if (PieceKinds.All.Contains(word)) { kinds.Add(word); meant.Add(word); continue; }
                var names = PieceNames.Called(intent, [PieceWord.Of(word)]);
                if (!Exists(names, record, stageNames) && names.Count == 1)
                    return await Refuse("no such piece", $"the map has no piece '{word}'. {Vocabulary(record)}", "piece");
                wanted.Add(names);
                meant.Add(Meant(word, names, record));
                if (word.Contains('#', StringComparison.Ordinal)) copies.AddRange(names);
            }
            asked = step => kinds.Any(kind => record.Is(step.Piece, kind))
                || wanted.Any(names => names.Any(PieceWord.Of(step.Piece.ToString()).Meets))
                || (step.Move is { } run && runs.Contains(run));
        }

        HashSet<string>? done = null;
        if (did is not null)
        {
            done = [.. Listed(did)];
            if (done.Count == 0)
                return await Refuse("no deed named", $"`did={did}` names none of {string.Join(", ", StepBlocks.All)}", "did");
            if (done.FirstOrDefault(word => !StepBlocks.All.Contains(word)) is { } other)
                return await Refuse("no such deed", $"'{other}' is not one of {string.Join(", ", StepBlocks.All)}", "did");
        }

        if (done is { Count: > 1 } && done.Contains(StepBlocks.Stands))
            return await Refuse("stands stands alone", $"`did={did}` asks what stands and what a step did at once: ask `stands` alone", "did");

        IReadOnlyList<Mask> masks = [];
        if (FindingQuery.Stated(http, "masks") is { } list)
        {
            var (read, wrong) = PaintRuleReader.Asked(list, layoutJson);
            if (wrong.Count > 0) return await Refuse("unreadable masks", string.Join("; ", wrong), "masks");
            masks = read;
        }

        var after = 0;
        int? through = null;
        foreach (var (word, stated) in (ReadOnlySpan<(string, string?)>)[("from", from), ("to", to)])
        {
            if (stated is null) continue;
            int position;
            if (int.TryParse(stated, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            {
                if (number > record.Steps.Count)
                    return await Refuse("no such step", $"the record has {record.Steps.Count} steps, so `{word}={stated}` names none", word);
                position = number;
            }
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

        var said = string.Join(", ", new[] { ("piece", piece is null ? null : string.Join(",", meant)), ("did", did), ("from", from), ("to", to), ("box", box), ("masks", FindingQuery.Stated(http, "masks")) }
            .Where(word => word.Item2 is not null).Select(word => $"{word.Item1}={word.Item2}"));
        var picture = format == "png" ? new PictureAsk(tone, quarter, Math.Clamp(cube, 1, 8), turned, copies) : null;
        return new RecordQuery(said, asked, done, within, after, through, format == "json", picture, masks);

        async Task<RecordQuery?> Refuse(string title, string message, string field)
        {
            await Refusals.UnreadableAsync(http, title, message, ct, field: field);
            return null;
        }
    }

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

    private static IEnumerable<string> Listed(string words) => words.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
}
