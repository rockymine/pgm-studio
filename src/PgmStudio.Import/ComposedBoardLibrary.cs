using PgmStudio.Export.Authors.Composition;
using System.Diagnostics;
using System.Text.Json;
using PgmStudio.Contracts;
using PgmStudio.Data.Compose;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using PgmStudio.Geom;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;

namespace PgmStudio.Import;

/// <summary>The rest of a library board's card, kept as its <c>card_json</c>.</summary>
internal sealed record ComposedBoardExtras(IReadOnlyList<Finding>? Complaints, LandSpendDto Spend);

/// <summary>Fills, judges and redraws the stored boards the Generator page browses, and turns a stored board into its card and its sketch.</summary>
public static class ComposedBoardLibrary
{
    /// <summary>How many boards the library holds for each size band and symmetry.</summary>
    public const int PerBand = 500;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>The library's row for a composed board, with its card and its picture.</summary>
    public static ComposedBoardRow RowOf(LibraryBoard board)
    {
        var (sketch, forms) = (board.Sketch, board.Forms);
        return new ComposedBoardRow
        {
            ComposerVersion = ComposerVersion.Current,
            Band = SizeBands.Of(board.Request.PlayersPerTeam),
            Symmetry = board.Request.Symmetry.Word(),
            Cell = board.Request.Cell,
            Seed = board.Request.Seed,
            Complaints = board.Complaints.Count,
            WoolCount = board.Stages.Plan.Wools.Count,
            Wools = "," + string.Concat(forms.Wools.Select(family => StructureNames.Family(family) + ",")),
            Hub = StructureNames.Form(forms.Hub),
            Frontline = StructureNames.Form(forms.Frontline),
            CardJson = JsonSerializer.Serialize(new ComposedBoardExtras(board.Complaints, Spend(board.Stages)), Json),
            LayoutJson = ProjectedLayout.Stored(sketch.Layout.ToJson()),
            IntentJson = JsonSerializer.Serialize(sketch.Intent, MapArtifactStore.Json),
            Svg = LayoutPicture.Svg(sketch.Layout, sketch.Intent, CardPixels),
            CreatedAt = DateTime.UtcNow,
        };
    }

    /// <summary>
    /// Compose what the current composer version is missing, up to <paramref name="perBand"/> boards for each of
    /// <paramref name="bands"/> and <paramref name="symmetries"/>, one board at a time from seed 0, skipping a
    /// seed already stored or composing nothing. Once every band and symmetry the feed offers holds
    /// <see cref="PerBand"/>, the boards other versions made are deleted. Returns how many it composed.
    /// </summary>
    public static async Task<int> FillAsync(
        ComposedBoardStore store, int perBand, IReadOnlyList<string> bands, IReadOnlyList<string> symmetries,
        Action<string> log, CancellationToken ct = default)
    {
        var composed = 0;
        foreach (var band in bands)
        foreach (var symmetry in symmetries)
        {
            var held = await store.SeedsAsync(ComposerVersion.Current, band, symmetry, ComposeRequest.DefaultCell, ct);
            var clock = Stopwatch.StartNew();
            var added = 0;
            // A seed that composes nothing is skipped; the bound keeps a composer that stops composing from
            // looping for ever.
            for (ulong seed = 0; held.Count < perBand && seed < (ulong)perBand * 4; seed++)
            {
                ct.ThrowIfCancellationRequested();
                if (held.Contains(seed) || LibraryBoard.Compose(band, symmetry, seed) is not { } board) continue;
                await store.InsertAsync(RowOf(board), ct);
                held.Add(seed);
                added++;
            }
            composed += added;
            log($"{band} {symmetry}: {held.Count} of {perBand} ({added} composed in {clock.Elapsed.TotalSeconds:F0} s)");
        }

        var complete = true;
        foreach (var band in SizeBands.All)
        foreach (var symmetry in LibraryBoard.Symmetries)
            complete &= (await store.SeedsAsync(ComposerVersion.Current, band, symmetry, ComposeRequest.DefaultCell, ct)).Count >= PerBand;
        if (complete && await store.DeleteOtherVersionsAsync(ComposerVersion.Current, ct) is > 0 and var dropped)
            log($"deleted {dropped} boards other composer versions made");
        if (await JudgeAsync(store, ct) is > 0 and var judged)
            log($"counted the complaints of {judged} boards");
        if (await RedrawAsync(store, ct) is > 0 and var redrawn)
            log($"redrew the pictures of {redrawn} boards");
        return composed;
    }

    /// <summary>Counts the complaints of every board without a count, and returns how many it judged.</summary>
    public static async Task<int> JudgeAsync(ComposedBoardStore store, CancellationToken ct = default)
    {
        var unjudged = await store.UnjudgedAsync(ct);
        foreach (var id in unjudged)
        {
            ct.ThrowIfCancellationRequested();
            var row = await store.OfAsync(id, ct);
            var intent = ComposedSketch.Stored(row.LayoutJson, row.IntentJson).Intent;
            var complaints = LibraryBoard.ComplaintsOf(ProjectedLayout.Of(row.LayoutJson, intent), intent, row.Cell);
            var extras = JsonSerializer.Deserialize<ComposedBoardExtras>(row.CardJson, Json)! with { Complaints = complaints };
            await store.SetComplaintsAsync(id, complaints.Count, JsonSerializer.Serialize(extras, Json), ct);
        }
        return unjudged.Count;
    }

    /// <summary>Pixels a block takes on a library card.</summary>
    private const int CardPixels = 2;

    /// <summary>Redraws the stored picture of every board whose picture is not the one its layout draws now, so
    /// a change to the renderer reaches the boards already stored. Returns how many it redrew.</summary>
    public static async Task<int> RedrawAsync(ComposedBoardStore store, CancellationToken ct = default)
    {
        var redrawn = 0;
        foreach (var id in await store.IdsAsync(ct))
        {
            ct.ThrowIfCancellationRequested();
            if (await store.PictureSourceAsync(id, ct) is not var (layoutJson, intentJson, stored)) continue;
            var sketch = ComposedSketch.Stored(layoutJson, intentJson);
            var picture = LayoutPicture.Svg(sketch.Layout, sketch.Intent, CardPixels);
            if (picture == stored) continue;
            await store.SetPictureAsync(id, picture, ct);
            redrawn++;
        }
        return redrawn;
    }

    /// <summary>The card for <paramref name="row"/>, labelled for <paramref name="players"/> per team.</summary>
    public static ComposeCard CardOf(ComposedBoardRow row, int players)
    {
        var extras = JsonSerializer.Deserialize<ComposedBoardExtras>(row.CardJson, Json)!;
        return new ComposeCard(
            new ComposeRequestDto(players, LibraryBoard.Teams, row.Symmetry, row.Cell, row.Seed, row.ComposerVersion, ComposeDescriptor.CurrentSchema),
            row.WoolCount,
            new StructureSummaryDto(Families(row.Wools), row.Hub, row.Frontline),
            extras.Complaints, row.Svg, extras.Spend);
    }

    /// <summary>The sketch of <paramref name="row"/> a map is made from, labelled for <paramref name="players"/>
    /// per team.</summary>
    public static ComposedSketch SketchOf(ComposedBoardRow row, int players)
    {
        var sketch = ComposedSketch.Stored(row.LayoutJson, row.IntentJson);
        return sketch with { Intent = Composer.Label(sketch.Intent, players, LibraryBoard.Teams, row.Seed) };
    }

    /// <summary>How often each wool family, hub form and frontline form appears across <paramref name="forms"/>.
    /// A family counts once per board however many approaches of it the board has, so every count reads against
    /// the same number of boards.</summary>
    public static ObservedForms Census(IReadOnlyList<(string Wools, string Hub, string Frontline)> forms)
    {
        Dictionary<string, int> wools = [], hubs = [], fronts = [];
        foreach (var (familiesHeld, hub, front) in forms)
        {
            foreach (var family in Families(familiesHeld).Distinct()) wools[family] = wools.GetValueOrDefault(family) + 1;
            hubs[hub] = hubs.GetValueOrDefault(hub) + 1;
            fronts[front] = fronts.GetValueOrDefault(front) + 1;
        }
        return new ObservedForms(forms.Count, wools, hubs, fronts);
    }

    private static List<string> Families(string held) =>
        [.. held.Split(',', StringSplitOptions.RemoveEmptyEntries)];

    /// <summary>What the unit spent, from the partition the box pipeline produced. The per-kind rows are box
    /// footprints; the unit's <b>land</b> is read off the filled pieces, the same reading the spend gate takes.
    /// The budget is the envelope's own, converted from blocks² to cells here so the client never has to know
    /// the cell size.</summary>
    private static LandSpendDto Spend(ComposedStages stages)
    {
        var byKind = stages.Unit.Rects.GroupBy(piece => piece.Box)
            .Select(box => (box.Key.Role, Land: box.Sum(piece => piece.Rect.Area), Box: box.Select(piece => piece.Rect).Aggregate((all, rect) => all.Around(rect)).Area))
            .GroupBy(box => box.Role)
            .Select(role => new BoxSpendDto(role.Key, role.Count(), role.Sum(box => box.Land), role.Sum(box => box.Box)))
            .OrderByDescending(kind => kind.LandCells)
            .ToList();
        return new LandSpendDto(
            stages.Envelope.Band,
            new LandAgainstBudgetDto((int)Math.Round(Composer.LandCells(stages.Unit, stages.Envelope.Cell)), stages.Envelope.UnitBudgetCells),
            new LandAgainstBudgetDto(
                MidCarver.StoneLandCells(stages.Envelope, stages.Mid.Stones), stages.Envelope.MidLandCells),
            byKind.Sum(kind => kind.FootprintCells),
            byKind);
    }
}
