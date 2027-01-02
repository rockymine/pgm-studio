using System.Text;
using System.Text.Json;
using fNbt;
using PgmStudio.Vocabulary;

namespace PgmStudio.Minecraft.Palette;

/// <summary>One stretch of a sign's line in one style.</summary>
public readonly record struct SignRun(string Text, string? Color = null, bool Bold = false, bool Italic = false);

/// <summary>What a tile entity says about how its block looks.</summary>
public static class TileReads
{
    /// <summary>The kind of head a player's head is, in a skull's <c>SkullType</c>.</summary>
    public const int PlayerHead = 3;

    private const string FormatCodes = "0123456789abcdef";

    /// <summary>The four lines of a sign, each in runs of one style.</summary>
    public static IReadOnlyList<IReadOnlyList<SignRun>> SignLines(NbtCompound tile) =>
        [.. Enumerable.Range(1, 4).Select(line => Line(tile.Get<NbtString>($"Text{line}")?.Value ?? ""))];

    private static List<SignRun> Line(string stored)
    {
        var runs = new List<SignRun>();
        try
        {
            using var parsed = JsonDocument.Parse(stored);
            Component(parsed.RootElement, new SignRun(""), runs);
        }
        catch (JsonException)
        {
            Coded(new SignRun(stored), runs);
        }
        return runs;
    }

    private static void Component(JsonElement component, SignRun style, List<SignRun> runs)
    {
        if (component.ValueKind == JsonValueKind.String) Coded(style with { Text = component.GetString()! }, runs);
        else if (component.ValueKind == JsonValueKind.Array)
            foreach (var part in component.EnumerateArray()) Component(part, style, runs);
        else if (component.ValueKind == JsonValueKind.Object)
        {
            if (component.TryGetProperty("color", out var color) && color.ValueKind == JsonValueKind.String)
                style = style with { Color = color.GetString() };
            if (component.TryGetProperty("bold", out var bold)) style = style with { Bold = bold.ValueKind == JsonValueKind.True };
            if (component.TryGetProperty("italic", out var italic))
                style = style with { Italic = italic.ValueKind == JsonValueKind.True };
            if (component.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
                Coded(style with { Text = text.GetString()! }, runs);
            if (component.TryGetProperty("extra", out var extra)) Component(extra, style, runs);
        }
    }

    private static void Coded(SignRun style, List<SignRun> runs)
    {
        var pieces = style.Text.Split('§');
        if (pieces[0].Length > 0) runs.Add(style with { Text = pieces[0] });
        foreach (var piece in pieces.Skip(1))
        {
            if (piece.Length == 0) continue;
            var code = char.ToLowerInvariant(piece[0]);
            if (FormatCodes.IndexOf(code) is var color and >= 0)
                style = style with { Color = ChatColorWords.All[color], Bold = false, Italic = false };
            else if (code == 'l') style = style with { Bold = true };
            else if (code == 'o') style = style with { Italic = true };
            else if (code == 'r') style = style with { Color = null, Bold = false, Italic = false };
            if (piece.Length > 1) runs.Add(style with { Text = piece[1..] });
        }
    }

    /// <summary>The picture a head wears, as its hash on the texture server, or null.</summary>
    public static string? SkinHash(NbtCompound tile) => OwnerSkin(tile.Get<NbtCompound>("Owner"));

    /// <summary>The hash of the picture an owner's profile names, or null.</summary>
    public static string? OwnerSkin(NbtCompound? owner)
    {
        var value = owner?.Get<NbtCompound>("Properties")?.Get<NbtList>("textures")?
            .OfType<NbtCompound>().FirstOrDefault()?.Get<NbtString>("Value")?.Value;
        if (value is null) return null;
        try
        {
            using var parsed = JsonDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(value)));
            var url = parsed.RootElement.GetProperty("textures").GetProperty("SKIN").GetProperty("url").GetString();
            var hash = url?[(url.LastIndexOf('/') + 1)..];
            return hash is { Length: >= 20 and <= 64 } && hash.All(char.IsAsciiHexDigitLower) ? hash : null;
        }
        catch (Exception fault) when (fault is FormatException or JsonException or KeyNotFoundException
                                          or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>What stands in a flower pot, in the words of its block state.</summary>
    public static string PotContents(NbtCompound tile)
    {
        var item = tile["Item"] switch
        {
            NbtString name => name.Value.Replace("minecraft:", ""),
            NbtInt number => number.Value switch
            {
                Blocks.Sapling => "sapling", Blocks.TallGrass => "tallgrass", Blocks.DeadBush => "deadbush",
                Blocks.Dandelion => "yellow_flower", Blocks.Flower => "red_flower", Blocks.BrownMushroom => "brown_mushroom",
                Blocks.RedMushroom => "red_mushroom", Blocks.Cactus => "cactus", _ => "",
            },
            _ => "",
        };
        var data = tile.Get<NbtInt>("Data")?.Value ?? 0;
        return item switch
        {
            "red_flower" => data >= 0 && data < Flowers.Length ? Flowers[data] : "empty",
            "yellow_flower" => "dandelion",
            "sapling" => data >= 0 && data < Blocks.Woods.Length ? $"{Blocks.Woods[data]}_sapling" : "empty",
            "red_mushroom" => "mushroom_red",
            "brown_mushroom" => "mushroom_brown",
            "deadbush" => "dead_bush",
            "tallgrass" => data == 2 ? "fern" : "empty",
            "cactus" => "cactus",
            _ => "empty",
        };
    }

    private static readonly string[] Flowers =
        ["rose", "blue_orchid", "allium", "houstonia", "red_tulip", "orange_tulip", "white_tulip", "pink_tulip", "oxeye_daisy"];
}
