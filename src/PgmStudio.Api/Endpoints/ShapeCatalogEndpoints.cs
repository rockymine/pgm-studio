using PgmStudio.Export.Authors.Composition;
using PgmStudio.Data.Compose;
using FastEndpoints;
using PgmStudio.Contracts;
using PgmStudio.Build.Render;

namespace PgmStudio.Api.Endpoints;

/// <summary>
/// GET /api/shapes/catalog — the vocabulary as cards. Unlike the browse feed this composes nothing and has no
/// cursor: <see cref="ShapeCatalog"/> is a bounded set derived from the emitters and the tuning constants, so
/// the whole thing is returned and the client filters in the page. Optional <c>kind</c> / <c>tier</c> /
/// <c>family</c> query filters narrow the returned cards; the counts always describe the <b>whole</b> catalog,
/// so a chip can say what it would show before it is picked.
/// </summary>
[Operation(Area.Shapes, "List every shape as a card")]
public sealed class ShapeCatalogEndpoint : EndpointWithoutRequest<CatalogPage>
{
    /// <summary>Pixels a block takes on a card: small, because the grid shows dozens at once.</summary>
    private const int CardScale = 2;

    /// <summary>Every card's picture, drawn once: the catalog is fixed, and drawing a card rasterizes its sketch.</summary>
    private static readonly Lazy<IReadOnlyDictionary<string, string>> Pictures =
        new(() => ShapeCatalog.All().ToDictionary(shape => shape.Id, shape => Picture(ComposedSketch.Of(shape.Plan))));

    private static string Picture(ComposedSketch sketch) => LayoutPicture.Svg(sketch.Layout.ToJson(), sketch.Intent, CardScale);

    public override void Configure()
    {
        Get("/shapes/catalog");
        Description(b => b.Reads(
            new QueryWord("kind", "Only the cards of these kinds, between commas. Absent shows every kind."),
            new QueryWord("tier", "Only the cards of these tiers, between commas: `in-mix`, `reachable`, "
                + "`emitter-only`. Absent shows every tier."),
            new QueryWord("family", "Only the cards of these families, between commas. Absent shows every family.")));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var kinds = Csv("kind");
        var tiers = Csv("tier");
        var families = Csv("family");

        var all = ShapeCatalog.All();
        var shapes = all
            .Where(s => kinds.Count == 0 || kinds.Contains(s.Kind))
            .Where(s => tiers.Count == 0 || tiers.Contains(TierToken(s.Tier)))
            .Where(s => families.Count == 0 || families.Contains(s.Family))
            .Select(s => new CatalogShapeDto(
                s.Id, s.Kind, s.Family, TierToken(s.Tier), s.BoxW, s.BoxH, s.LaneWidth,
                s.Knobs, s.Note, Pictures.Value[s.Id]))
            .ToList();

        var page = new CatalogPage(
            shapes,
            all.Count,
            Tally(all, s => TierToken(s.Tier)),
            Tally(all, s => s.Family),
            Tally(all, s => s.Kind));
        await Send.ResponseAsync(page, cancellation: ct);
    }

    /// <summary>The tier's wire token — hyphenated lowercase, the same shape as every other filter token the
    /// client holds.</summary>
    private static string TierToken(CatalogTier tier) => tier switch
    {
        CatalogTier.InMix => "in-mix",
        CatalogTier.Reachable => "reachable",
        _ => "emitter-only",
    };

    private static Dictionary<string, int> Tally(
        IReadOnlyList<CatalogShape> shapes, Func<CatalogShape, string> key) =>
        shapes.GroupBy(key).ToDictionary(g => g.Key, g => g.Count());

    private List<string> Csv(string name) =>
        (Query<string?>(name, isRequired: false) ?? string.Empty)
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(x => x.ToLowerInvariant()).ToList();
}
