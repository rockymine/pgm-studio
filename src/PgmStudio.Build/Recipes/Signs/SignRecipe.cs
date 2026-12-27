using PgmStudio.Build.Place;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using System.Text.Json;
using fNbt;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.Signs;

/// <summary>One formatted line of sign text: the string plus an optional colour (a Minecraft chat-colour
/// name) and bold/italic flags. Serialised as a 1.8 JSON text component.</summary>
public readonly record struct SignLine(string Text, string? Color = null, bool Bold = false, bool Italic = false);

/// <summary>One sign on a wall.</summary>
/// <param name="At">Its place in the frame of its stamp.</param>
/// <param name="Facing">The side its text faces.</param>
/// <param name="Lines">Its text, up to four lines.</param>
public sealed record WallSign(BlockPlace At, Side Facing, IReadOnlyList<SignLine> Lines);

/// <summary>What the signs of a map are laid from: wall-sign blocks, their text as JSON components, and the chat colour near a wool colour.</summary>
public static class SignRecipe
{
    private const string EmptyLine = "{\"text\":\"\"}";

    // Wool colour slug → nearest Minecraft chat-colour name (the 16 dyes don't all have exact chat colours).
    private static readonly Dictionary<string, string> WoolChatColor = new()
    {
        ["white"] = "white", ["orange"] = "gold", ["magenta"] = "light_purple", ["light_blue"] = "aqua",
        ["yellow"] = "yellow", ["lime"] = "green", ["pink"] = "light_purple", ["gray"] = "dark_gray",
        ["silver"] = "gray", ["cyan"] = "dark_aqua", ["purple"] = "dark_purple", ["blue"] = "blue",
        ["brown"] = "dark_red", ["green"] = "dark_green", ["red"] = "red", ["black"] = "black",
    };

    /// <summary>Nearest chat-colour name for a wool colour slug (defaults to white).</summary>
    public static string ChatColor(string woolSlug)
        => WoolChatColor.GetValueOrDefault(WoolColors.Nearest(woolSlug), "white");

    /// <summary>Serialise one line as a 1.8 JSON text component.</summary>
    public static string LineJson(SignLine line)
    {
        var obj = new Dictionary<string, object> { ["text"] = line.Text };
        if (line.Color is not null) obj["color"] = line.Color;
        if (line.Bold) obj["bold"] = true;
        if (line.Italic) obj["italic"] = true;
        return JsonSerializer.Serialize(obj);
    }

    /// <summary>A <c>Sign</c> tile entity at the given coords with up to four lines (extras ignored, missing
    /// lines blank).</summary>
    public static NbtCompound Sign(int x, int y, int z, IReadOnlyList<SignLine> lines)
    {
        var sign = new NbtCompound
        {
            new NbtString("id", "Sign"),
            new NbtInt("x", x),
            new NbtInt("y", y),
            new NbtInt("z", z),
        };
        for (var i = 0; i < 4; i++)
            sign.Add(new NbtString($"Text{i + 1}", i < lines.Count ? LineJson(lines[i]) : EmptyLine));
        return sign;
    }

    /// <summary>A block of bedrock with a sign on its south face, or none where it has no lines.</summary>
    /// <param name="holder">What the piece calls the block.</param>
    /// <param name="sign">What the piece calls the sign.</param>
    /// <param name="lines">The text of the sign, or null.</param>
    public static IReadOnlyList<StampPart> Holder(string holder, string sign, IReadOnlyList<SignLine>? lines) =>
    [
        StampPart.Of(holder, [(0, 0, 0)], Blocks.Bedrock),
        .. lines is null ? Array.Empty<StampPart>() : [OnWalls(sign, [new WallSign((0, 0, 1), Side.South, lines)])],
    ];

    /// <summary>A part of wall signs, each a sign block fronting its side and its tile entity.</summary>
    public static StampPart OnWalls(string part, IReadOnlyList<WallSign> signs) =>
        new(part,
            [.. signs.Select(sign => new LaidBlock(sign.At.X, sign.At.Y, sign.At.Z, Blocks.WallSign, BlockGeometry.Fronting(sign.Facing)))],
            [.. signs.Select(sign => Sign(sign.At.X, sign.At.Y, sign.At.Z, sign.Lines))]);
}
