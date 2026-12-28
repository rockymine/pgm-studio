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
/// <param name="Keeps">Which steps <c>piece=</c> and <c>stage=</c> ask about, or null.</param>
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
    /// <summary>The words as the schema publishes them.</summary>
    public static readonly QueryWord[] Words =
    [
        .. StepWords.Words,
        new("did", "List only what a step did to blocks, several with a comma: " + string.Join(", ", StepBlocks.All.Select(word => $"`{word}`"))
            + ". A removed block counts only where one stood. `stands`, asked alone, is what the steps asked still hold after `to`."),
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
        var (did, format) = (FindingQuery.Stated(http, "did"), FindingQuery.Stated(http, "format"));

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

        HashSet<string>? done = null;
        if (did is not null)
        {
            done = [.. StepWords.Listed(did)];
            if (done.Count == 0)
                return await Refuse("no deed named", $"`did={did}` names none of {string.Join(", ", StepBlocks.All)}", "did");
            if (done.FirstOrDefault(word => !StepBlocks.All.Contains(word)) is { } other)
                return await Refuse("no such deed", $"'{other}' is not one of {string.Join(", ", StepBlocks.All)}", "did");
        }

        if (done is { Count: > 1 } && done.Contains(StepBlocks.Stands))
            return await Refuse("stands stands alone", $"`did={did}` asks what stands and what a step did at once: ask `stands` alone", "did");

        if (await StepWords.ReadAsync(http, () => Task.FromResult(intent), record, stages, stageNames, layoutJson, refusesUnknown: true, ct) is not { } narrowed)
            return null;
        var (pieces, inStages) = (narrowed.Pieces, narrowed.Stages);
        Func<BuildStep, bool>? keeps = pieces is null && inStages is null ? null
            : step => (pieces is null || pieces.Takes(step, record)) && (inStages is null || inStages.Contains(step.Stage));

        var said = string.Join(", ", new[] { ("piece", pieces?.Said), ("stage", FindingQuery.Stated(http, "stage")), ("did", did),
                ("from", FindingQuery.Stated(http, "from")), ("to", FindingQuery.Stated(http, "to")), ("box", FindingQuery.Stated(http, "box")),
                ("masks", FindingQuery.Stated(http, "masks")) }
            .Where(word => word.Item2 is not null).Select(word => $"{word.Item1}={word.Item2}"));
        var picture = format == "png" ? new PictureAsk(tone, quarter, Math.Clamp(cube, 1, 8), turned, pieces?.Copies ?? []) : null;
        return new RecordQuery(said, keeps, done, narrowed.Box, narrowed.After, narrowed.Through, format == "json", picture, narrowed.Masks);

        async Task<RecordQuery?> Refuse(string title, string message, string field)
        {
            await Refusals.UnreadableAsync(http, title, message, ct, field: field);
            return null;
        }
    }
}
