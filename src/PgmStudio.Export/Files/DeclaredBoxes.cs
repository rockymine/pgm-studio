using PgmStudio.Build.Render;
using PgmStudio.Geom;
using PgmStudio.Pgm;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export;

/// <summary>What a map declares, as the coloured boxes the renders of a built world draw.</summary>
public static class DeclaredBoxes
{
    /// <summary>The kind of an <see cref="Overlay"/> that is the region of an apply rule.</summary>
    public const string Rule = "rule region";

    /// <summary>One declared place or rule region seen from above, with the colour and the label it is drawn in.</summary>
    public sealed record Overlay(ColumnRect Blocks, int PackedRgb, string Kind, string Label);

    /// <summary>The goals and spawns in their own colours, then every apply rule's region once.</summary>
    public static IReadOnlyList<Overlay> Overlays(MapXml? map)
    {
        if (map is null) return [];
        var teamColors = map.Teams.ToDictionary(team => team.Id, team => TeamRgb(team.Color));
        int ColorOf(DeclaredPlace place) => place.Kind == PieceKinds.WoolRoom ? WoolColors.RgbOf(place.Name)
            : teamColors.GetValueOrDefault(place.Team, 0xFFFFFF);

        return
        [
            .. DeclaredPlaces.Of(map).Select(place => new Overlay(
                (place.IsPoint || place.Kind == PieceKinds.Spawn ? place.Box.Expand(1) : place.Box).Footprint,
                ColorOf(place), place.Kind, Label(place))),
            .. map.ApplyRules.SelectMany(rule => RegionBoxes.FootprintXZ(map.Regions, rule.RegionId)
                .Select(box => new Overlay(box.Footprint, 0xF0F0F0, Rule, RuleLabel(map, rule.RegionId))))
                .DistinctBy(overlay => overlay.Blocks),
        ];
    }

    private static string RuleLabel(MapXml map, string regionId) =>
        map.Regions.GetValueOrDefault(regionId) is { Type: "negative", Children: [var inside, ..] } ? inside : regionId;

    /// <summary>The goals and spawns a walk has to join, spawns and wools first.</summary>
    public static IReadOnlyList<GroundReach.Marker> Markers(MapXml? map) => map is null ? [] :
    [
        .. DeclaredPlaces.Of(map)
            .OrderBy(place => place.Kind switch { PieceKinds.Spawn => 0, PieceKinds.WoolRoom => 1, _ => 2 })
            .Select(place => new GroundReach.Marker(place.Box, Label(place))),
    ];

    private static string Label(DeclaredPlace place) => place.Kind switch
    {
        PieceKinds.Core => "core",
        PieceKinds.WoolRoom => $"wool {place.Name}",
        _ => $"{place.Kind} {place.Name}",
    };

    private static int TeamRgb(string color) => color.Trim().ToLowerInvariant() switch
    {
        "dark red" => 0xAA0000,
        "red" => 0xFF5555,
        "blue" => 0x5555FF,
        "dark blue" => 0x0000AA,
        "green" => 0x55FF55,
        "dark green" => 0x00AA00,
        "yellow" => 0xFFFF55,
        "gold" => 0xFFAA00,
        "aqua" => 0x55FFFF,
        "dark aqua" => 0x00AAAA,
        "purple" or "light purple" => 0xFF55FF,
        "dark purple" => 0xAA00AA,
        "gray" or "grey" => 0xAAAAAA,
        "dark gray" or "dark grey" => 0x555555,
        "black" => 0x000000,
        "white" => 0xFFFFFF,
        _ => 0xFFFFFF,
    };
}
