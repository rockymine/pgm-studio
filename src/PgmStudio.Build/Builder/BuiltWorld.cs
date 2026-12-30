using PgmStudio.Build.Place;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Builder;

/// <summary>A built world, with the intent it was built from and everything a check reads of the build.</summary>
/// <param name="World">The world.</param>
/// <param name="SpawnX">The world spawn's x.</param>
/// <param name="SpawnY">The world spawn's y.</param>
/// <param name="SpawnZ">The world spawn's z.</param>
/// <param name="Standing">Where every piece of the intent stands in it.</param>
/// <param name="Provenance">The build record.</param>
/// <param name="Shells">The building each kind of room was finished with.</param>
/// <param name="Declined">What the build said, or null; read <see cref="Declines"/>.</param>
/// <param name="Columns">The solid runs the ground was laid from.</param>
/// <param name="Dressing">What the dressing placed and what it declined.</param>
/// <param name="Ground">The first air course over each ground column.</param>
/// <param name="PieceLayers">The layers of <paramref name="Columns"/> that belong to a piece.</param>
/// <param name="Enclosures">The underground sections, each image apart.</param>
/// <param name="SurfaceByLayer">The first air course over each layer's own span.</param>
/// <param name="Regions">The columns of each <see cref="PlayRegions"/> word, or null without dressing.</param>
/// <param name="Ended">What ended the build early, or null.</param>
public sealed record BuiltWorld(
    VoxelWorld World, int SpawnX, int SpawnY, int SpawnZ, Standing Standing, WorldProvenance Provenance,
    RoomShells Shells,
    IReadOnlyList<Finding>? Declined = null,
    IReadOnlyList<ColumnSegment>? Columns = null,
    DressingPlacement Dressing = default,
    IReadOnlyDictionary<Column, int>? Ground = null,
    IReadOnlySet<string>? PieceLayers = null,
    IReadOnlyList<Enclosure>? Enclosures = null,
    IReadOnlyDictionary<string, IReadOnlyDictionary<Column, int>>? SurfaceByLayer = null,
    IReadOnlyDictionary<string, Columns>? Regions = null,
    StageEnd? Ended = null)
{
    /// <summary>What the map's lines state of the rules, or null.</summary>
    public IReadOnlyList<StatedRule>? Rules { get; init; }

    /// <summary>The places whose tile took the colour of a team's land.</summary>
    public IReadOnlySet<BlockPlace> TeamColoured { get; init; } = new HashSet<BlockPlace>();

    /// <summary>The intent it was built from, as its author stated it.</summary>
    public MapIntent Intent => Standing.Intent;

    /// <summary>The tops of <paramref name="layer"/>, or <see cref="Surface"/> for no layer and for one without ground.</summary>
    public IReadOnlyDictionary<Column, int> SurfaceFor(string? layer) =>
        layer is { Length: > 0 } named && SurfaceByLayer?.TryGetValue(named, out var tops) == true ? tops! : Surface;

    /// <summary>The first air course over the ground of each column, pieces left out.</summary>
    public IReadOnlyDictionary<Column, int> Surface => Ground ?? Empty;

    /// <summary>The course over what is left of each column's drawn ground (<see cref="HeightDifference.LeftOf(Space, Column)"/>), a column cut away left out.</summary>
    public IReadOnlyDictionary<Column, int> GroundLeft()
    {
        var space = new Space(Provenance, World, Surface: Surface);
        var left = new Dictionary<Column, int>(Surface.Count);
        foreach (var column in Surface.Keys)
            if (HeightDifference.LeftOf(space, column) is { } course) left[column] = course;
        return left;
    }

    private static readonly IReadOnlyDictionary<Column, int> Empty =
        new Dictionary<Column, int>();

    /// <summary>What it states to a measure: its ground by layer, its underground sections, its buildings and boulders.</summary>
    public StatedLayout Stated => new([],
        Columns?.GroupBy(run => run.Layer).Select(layer => new StatedLayer(layer.Key,
            layer.GroupBy(run => run.Cell).ToDictionary(cell => cell.Key, cell => cell.Min(run => run.YFloor)), PieceLayers?.Contains(layer.Key) == true)).ToList(),
        [
            .. (Enclosures ?? []).Select(enclosure => new StatedEnclosure(enclosure.Id,
                CourseSet.Span(enclosure.Floor.Values.DefaultIfEmpty(enclosure.RoofY).Min(), enclosure.RoofY - 1),
                enclosure.Bedrock, enclosure.Fill, enclosure.Roofed.ToDictionary(cell => cell, enclosure.RoofYAt))),
        ],
        Dressing.WholeStamps, Lifted: Dressing.Lifted, Distances: Dressing.Distances, Losses: Dressing.Losses) { Aloft = Dressing.Aloft, Rules = Rules };

    /// <summary>Everything the build said, the refusal that ended it first and as a complaint.</summary>
    public IReadOnlyList<Finding> Declines => [.. Ended?.Findings.Select(finding => finding.AsComplaint()) ?? [], .. (Declined ?? []).Select(Stepped)];

    private Finding Stepped(Finding said)
    {
        if (said.Step is not null || said.Stage is null) return said;
        var named = said.SubjectIds.Select(PieceWord.Of).ToList();
        var first = Provenance.Steps.FirstOrDefault(step => named.Any(PieceWord.Of(step.Piece.ToString()).Meets));
        return first is null ? said : said with { Step = first.Index + 1 };
    }
}
