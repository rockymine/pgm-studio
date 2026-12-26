using System.Globalization;
using System.Text;
using System.Text.Json;
using FastEndpoints;
using PgmStudio.Api.Access;
using PgmStudio.Api.Services;
using PgmStudio.Build.Builder;
using PgmStudio.Build.Reading;
using PgmStudio.Contracts;
using PgmStudio.Criteria;
using PgmStudio.Export;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Render.Debug;
using PgmStudio.Render.Eye;
using PgmStudio.Render.Isometric;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Api.Endpoints;

/// <summary>POST /api/preview: a posted sketch, built like a map and drawn from every side.</summary>
[CostlyRead]
[Queued]
[Operation(Area.World, "Draw a sketch from every side without storing a map")]
internal sealed class PreviewEndpoint(BlockTextureStore textures) : EndpointWithoutRequest
{
    private const int Tile = 380, Columns = 3, FootnoteLines = 4, FootnoteWidth = 115;

    private const string Picture = "picture", Isometric = "isometric";

    private static readonly string[] EyeWords = ["yaw", "pitch", "look", "from", "eye"];

    public override void Configure()
    {
        Post("/preview");
        Description(b => b.Accepts<SketchLayout>("application/json").Png().AlsoText().Refuses(400, 422).Reads(
            new QueryWord(Picture, "`isometric` draws the same corners as isometric pictures, which is also what "
                + "is drawn where the studio has no block textures.", [Isometric]),
            new QueryWord("yaw", "With `pitch`, `look`, `from` or `eye`: one large picture in the words of `render/eye`. "
                + "Without `look` it holds everything that stands."),
            new QueryWord("pitch", "Degrees below the horizon, as in `render/eye`."),
            new QueryWord("look", "As in `render/eye`."),
            new QueryWord("from", "As in `render/eye`."),
            new QueryWord("eye", "As in `render/eye`."),
            new QueryWord("cut", "As in `render/eye`.", ["0", "1"])));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var posted = await RawBody.ReadAsync(HttpContext, ct);
        var layoutJson = await PostedLayout.BuildAsync(HttpContext, () => PreviewSketch.Of(posted), ct);
        if (layoutJson is null || !await PostedLayout.CheckAsync(HttpContext, layoutJson, ct)) return;
        var intent = new MapIntent();
        var built = await PostedLayout.BuildAsync(HttpContext, () => BuiltWorlds.Of(layoutJson, intent), ct);
        if (built is null) return;

        var record = built.Provenance;
        var props = record.Steps.Select(step => record.WholePieceOf(step.Piece))
            .Where(id => PieceKinds.Props.Contains(id.Kind)).Distinct().Where(id => record.BoxOf(id) is not null).ToList();
        var things = PreviewSketch.StatesLayers(posted)
            ? record.Steps.Select(step => record.WholePieceOf(step.Piece)).Distinct().ToList()
            : props;
        var blocks = things.SelectMany(id => record.WholeOf(id)).GroupBy(column => column.Key)
            .ToDictionary(column => column.Key, column => column.Select(at => at.Value).Aggregate((one, two) => one.Union(two)));
        if (blocks.Count == 0)
        {
            await Refusals.WriteAsync(HttpContext, 422, "nothing stands", built.Declines.Count > 0 ? built.Declines
                : [new Finding(RequestRules.NothingToRead, "nothing stands after the build")], ct);
            return;
        }

        var space = MapWalk.Built(built, null, new MapDocuments(intent, layoutJson)).Space!;
        var complaints = SketchLayoutCheck.Check(layoutJson).AsComplaints()
            .Concat(built.Declines)
            .Concat(CriteriaCatalogue.Judge(space)
                .Where(one => !one.Met && one.Subject.Piece is { OfTheGround: false })
                .Select(one => one.Raised() with { Severity = Severity.Complaint }))
            .ToList();
        Complaints.Add(HttpContext, complaints);

        var whole = BlockCuboid.FromLast(
            blocks.Keys.Min(at => at.X), blocks.Values.Min(courses => courses.Lowest), blocks.Keys.Min(at => at.Z),
            blocks.Keys.Max(at => at.X), blocks.Values.Max(courses => courses.Highest), blocks.Keys.Max(at => at.Z));

        if (TextAnswer.Wanted(HttpContext))
        {
            await TextAnswer.WriteAsync(HttpContext, TextOf(built, props, whole, complaints), ct);
            return;
        }

        var (set, reason) = await textures.GetAsync(ct);
        var asked = EyeWords.Any(word => Asked(word) is not null);
        if (asked)
        {
            if (set is null)
            {
                await Refusals.WriteAsync(HttpContext, 503, "no block textures",
                    [new Finding(RequestRules.TexturesUnavailable, reason ?? "the studio has no block textures")], ct);
                return;
            }
            await OneAsync(built, set, whole, ct);
            return;
        }

        var footnote = Footnote(complaints);
        var title = string.Create(CultureInfo.InvariantCulture,
            $"{whole.Width} wide, {whole.Height} high, {whole.Depth} deep");
        var tiles = set is null || Asked(Picture) == Isometric ? Isometrics(built, whole) : Eyes(built, set, blocks, whole);
        await Send.BytesAsync(DebugMosaic.Png(tiles, Columns, Tile, title, footnote), contentType: "image/png", cancellation: ct);
    }

    private string? Asked(string word) => Query<string?>(word, isRequired: false) is { Length: > 0 } value ? value : null;

    private async Task OneAsync(BuiltWorld built, BlockTextureSet set, BlockCuboid whole, CancellationToken ct)
    {
        var all = string.Create(CultureInfo.InvariantCulture,
            $"{whole.MinX},{whole.MinY},{whole.MinZ},{whole.MaxX},{whole.MaxY},{whole.MaxZ}");
        var placed = Asked("look") is not null || Asked("from") is not null || Asked("eye") is not null;
        EyeShot? shot;
        try
        {
            var aim = EyeAim.Read(word => word == "look" && !placed ? all : Asked(word));
            using (await EyeRenders.TurnAsync(ct)) shot = EyeReadEndpoint.Shot(built, set, aim);
        }
        catch (ArgumentException fault)
        {
            await Refusals.UnreadableAsync(HttpContext, "cannot draw that", fault, ct);
            return;
        }
        if (shot is null)
        {
            await Refusals.WriteAsync(HttpContext, 422, "nothing to draw",
                [new Finding(RequestRules.NothingToRead, "no place to stand sees it")], ct);
            return;
        }
        await Send.BytesAsync(shot.Png, contentType: "image/png", cancellation: ct);
    }

    private static List<DebugTile> Eyes(BuiltWorld built, BlockTextureSet set, IReadOnlyDictionary<Column, CourseSet> blocks,
        BlockCuboid whole)
    {
        var scene = EyeScene.Of(built.World, set);
        var alone = EyeScene.Of(built.World.Cut(blocks.Select(column => (column.Key, column.Value))), set);

        DebugTile Of(EyeScene seen, double yaw, double pitch, string caption) =>
            new DebugImageTile(seen.Draw(EyeScene.Holding(whole, yaw, pitch, 50, Tile, Tile), Tile, Tile).Png(), caption);

        return
        [
            .. new[] { (45, "north-east"), (135, "south-east"), (225, "south-west"), (315, "north-west") }
                .Select(corner => Of(scene, corner.Item1, 25, $"from the {corner.Item2}")),
            Of(scene, 180, 90, "from above, north is up"),
            Of(alone, 180, -90, "from below"),
        ];
    }

    private static List<DebugTile> Isometrics(BuiltWorld built, BlockCuboid whole)
    {
        var scale = Math.Clamp(Tile / (whole.Width + whole.Depth + 1), 2, 24);
        return [.. Enumerable.Range(0, 4).Select(quarter => (DebugTile)new DebugImageTile(
            BoardIsometric.Isometric(built.World, quarter, scale, "")!, $"from the {BoardIsometric.Corners[quarter]}"))];
    }

    private static string Footnote(IReadOnlyList<Finding> complaints)
    {
        var lines = complaints.SelectMany(one => DebugMosaic.WrapCaption(one.Message, FootnoteWidth)).ToList();
        if (lines.Count > FootnoteLines) lines = [.. lines.Take(FootnoteLines - 1), $"{complaints.Count} complaints, all of them with format=text"];
        return string.Join('\n', lines);
    }

    private static string TextOf(BuiltWorld built, IReadOnlyList<PieceId> props, BlockCuboid whole,
        IReadOnlyList<Finding> complaints)
    {
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"stands {whole.Width} wide, {whole.Height} high, {whole.Depth} deep\n\n");
        text.Append("piece   size wide x high x deep   lowest   highest   blocks\n");
        foreach (var id in props)
        {
            if (built.Provenance.BoxOf(id) is not { } box) continue;
            var blocks = built.Provenance.WholeOf(id).Sum(column => column.Value.Courses().Count());
            text.Append(CultureInfo.InvariantCulture,
                $"{id}   {box.Width} x {box.Height} x {box.Depth}   y {box.MinY}   y {box.LastY}   {blocks}\n");
        }
        text.Append(CultureInfo.InvariantCulture, $"\ncomplaints {complaints.Count}\n");
        foreach (var finding in complaints) text.Append(CultureInfo.InvariantCulture, $"- {finding.Message}\n");
        return text.ToString();
    }
}
