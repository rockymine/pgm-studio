using PgmStudio.Build.Render;
using PgmStudio.Geom;
using PgmStudio.Pgm;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export;

/// <summary>What a map declares, as the coloured boxes the renders of a built world draw.</summary>
public static class DeclaredBoxes
{
    /// <summary>The goals and spawns filled in their own colours, and every apply rule's region outlined.</summary>
    public static IReadOnlyList<TopDownRender.Overlay> Overlays(MapXml? map)
    {
        if (map is null) return [];
        var teamColors = map.Teams.ToDictionary(team => team.Id, team => TeamRgb(team.Color));
        int ColorOf(DeclaredPlace place) => place.Kind == ThingKinds.WoolRoom ? WoolColors.RgbOf(place.Name)
            : teamColors.GetValueOrDefault(place.Team, 0xFFFFFF);

        return
        [
            .. DeclaredPlaces.Of(map).Select(place => new TopDownRender.Overlay(
                place.IsPoint || place.Kind == ThingKinds.Spawn ? place.Box.Expand(1) : place.Box,
                ColorOf(place), true, Label(place))),
            .. map.ApplyRules.SelectMany(rule => RegionBoxes.Of(map.Regions, rule.RegionId)
                .Select(box => new TopDownRender.Overlay(box, 0xF0F0F0, false, $"apply {rule.RegionId}"))),
        ];
    }

    /// <summary>The goals and spawns a walk has to join, spawns and wools first.</summary>
    public static IReadOnlyList<TraversabilityRender.Marker> Markers(MapXml? map) => map is null ? [] :
    [
        .. DeclaredPlaces.Of(map)
            .OrderBy(place => place.Kind switch { ThingKinds.Spawn => 0, ThingKinds.WoolRoom => 1, _ => 2 })
            .Select(place => new TraversabilityRender.Marker(place.Box, Label(place), place.Kind switch
            {
                ThingKinds.Spawn => 0x34d399,
                ThingKinds.WoolRoom => 0xfbbf24,
                _ => 0xfb923c,
            })),
    ];

    private static string Label(DeclaredPlace place) => place.Kind switch
    {
        ThingKinds.Core => "core",
        ThingKinds.WoolRoom => $"wool {place.Name}",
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
