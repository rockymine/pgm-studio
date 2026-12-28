using System.Text.Json;
using PgmStudio.Build.Masks;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>The house a kind of room is built as: a form and its paint.</summary>
/// <param name="Style">The form.</param>
/// <param name="Paint">The paint rules laid over it, none for plain oak.</param>
public sealed record RoomShell(HouseStyle Style, IReadOnlyList<PaintRuleJson> Paint)
{
    /// <summary>The wool room of a map that states none: bedrock with a band in the wool's colour.</summary>
    public static RoomShell Wool { get; } = new(HouseStyle.Wool, Bedrock(Blocks.Wool));

    /// <summary>The spawn of a map that states none: bedrock with a band in the team's colour.</summary>
    public static RoomShell Spawn { get; } = new(HouseStyle.Spawn, Bedrock(Blocks.StainedClay));

    private static IReadOnlyList<PaintRuleJson> Bedrock(int band) =>
    [
        new() { Id = "bedrock", Masks = [new() { Kind = MaskKinds.Height, From = 0 }], Material = Stated(new SolidMaterial(Blocks.Bedrock)) },
        new()
        {
            Id = "band", Masks = [new() { Kind = MaskKinds.Blocks, Parts = [StampParts.Wall] }, new() { Kind = MaskKinds.Height, From = 4, To = 4 }],
            Material = Stated(new TeamTintedMaterial(band, new SolidMaterial(Blocks.Bedrock))),
        },
    ];

    private static JsonElement Stated(TerrainMaterial material) => JsonSerializer.SerializeToElement(material, TerrainThemeJson.Options);
}

/// <summary>The house of each kind of room, null for a kind that stands on open ground.</summary>
/// <param name="Wool">The house of a wool room.</param>
/// <param name="Spawn">The house of a spawn.</param>
public readonly record struct RoomShells(RoomShell? Wool, RoomShell? Spawn)
{
    /// <summary>What a map that states neither is built with.</summary>
    public static RoomShells BuiltIn { get; } = new(RoomShell.Wool, RoomShell.Spawn);
}

/// <summary>Reads the houses a map gives its rooms.</summary>
public static class RoomStyleScope
{
    /// <summary>The houses a map gives its rooms, the built-in ones where it states none.</summary>
    /// <param name="layoutJson">The layout that states them, or null for a map without one.</param>
    public static RoomShells StylesOf(string? layoutJson)
    {
        var bound = layoutJson is null ? null : SketchLayout.Parse(layoutJson)?.RoomStyles;
        return new RoomShells(Shell(bound?.Wool, RoomShell.Wool), Shell(bound?.Spawn, RoomShell.Spawn));
    }

    /// <summary>The refusal of a form too tall for the smallest room, or none.</summary>
    public static Findings Check(HouseStyle? style, string field)
    {
        if (style is null) return Findings.None;
        var span = RoomFrames.LeastSpan;
        return StatedCheck.Of([new StatedRect(LayoutRoles.RoomShell, ColumnRect.FromSize(0, 0, span, span), Top: style.TopCourseOver(span, span))], field: field);
    }

    /// <summary>The house a room is built as, or null for open ground.</summary>
    /// <param name="house">What the room states.</param>
    /// <param name="mapWide">What the map gives its kind.</param>
    /// <param name="builtIn">What a form that cannot be read falls back to.</param>
    public static RoomShell? ShellOf(RoomHouse? house, RoomShell? mapWide, RoomShell builtIn)
    {
        if (StyleOf(house, mapWide?.Style, builtIn.Style) is not { } style) return null;
        var given = mapWide ?? builtIn;
        return new RoomShell(style, PaintIn(house?.Paint) ?? (ReferenceEquals(style, given.Style) ? given.Paint : []));
    }

    /// <summary>The form of the house a room is built as, or null for open ground.</summary>
    /// <param name="house">What the room states.</param>
    /// <param name="mapWide">What the map gives its kind.</param>
    /// <param name="builtIn">What a form that cannot be read falls back to.</param>
    public static HouseStyle? StyleOf(RoomHouse? house, HouseStyle? mapWide, HouseStyle builtIn) => house?.Style.ValueKind switch
    {
        null or JsonValueKind.Undefined => mapWide,
        JsonValueKind.Null => null,
        _ => HouseStyleJson.DeserializeOr(house.Style.GetRawText(), mapWide ?? builtIn),
    };

    /// <summary>The rules of a stated paint; null for one that does not read.</summary>
    public static IReadOnlyList<PaintRuleJson>? PaintIn(JsonElement? stated)
    {
        if (stated is not { ValueKind: JsonValueKind.Array } rules) return null;
        try { return rules.Deserialize<List<PaintRuleJson>>(); }
        catch (JsonException) { return null; }
    }

    private static RoomShell? Shell(JsonElement? bound, RoomShell builtIn)
    {
        if (bound is not { } stated || stated.ValueKind == JsonValueKind.Undefined) return builtIn;
        if (stated.ValueKind != JsonValueKind.Object) return stated.ValueKind == JsonValueKind.Null ? null : builtIn;
        return ShellOf(new RoomHouse { Style = Member(stated, "style") ?? default, Paint = Member(stated, "paint") }, builtIn, builtIn);
    }

    private static JsonElement? Member(JsonElement stated, string name) => stated.TryGetProperty(name, out var member) ? member : null;
}
