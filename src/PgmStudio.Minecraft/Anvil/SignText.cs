using System.Text;
using System.Text.Json;
using fNbt;

namespace PgmStudio.Minecraft.Anvil;

/// <summary>What a sign says, read from its tile entity.</summary>
public static class SignText
{
    /// <summary>The four lines of a sign, joined by line breaks and without their formatting.</summary>
    public static string Of(NbtCompound sign)
    {
        var lines = new string[4];
        for (var i = 0; i < 4; i++)
            lines[i] = PlainTextComponent(Nbt.Str(sign.Get($"Text{i + 1}")) ?? "");
        return string.Join("\n", lines);
    }

    private static string PlainTextComponent(string raw)
    {
        raw = raw.Trim();
        if (raw.Length == 0 || (raw[0] != '{' && raw[0] != '[' && raw[0] != '"')) return raw;   // Minecraft before 1.8 stores a line as plain text
        try
        {
            using var doc = JsonDocument.Parse(raw);
            var sb = new StringBuilder();
            CollectText(doc.RootElement, sb);
            return sb.ToString();
        }
        catch { return raw; }
    }

    private static void CollectText(JsonElement el, StringBuilder sb)
    {
        switch (el.ValueKind)
        {
            case JsonValueKind.String: sb.Append(el.GetString()); break;
            case JsonValueKind.Array: foreach (var c in el.EnumerateArray()) CollectText(c, sb); break;
            case JsonValueKind.Object:
                if (el.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String) sb.Append(t.GetString());
                if (el.TryGetProperty("extra", out var ex)) CollectText(ex, sb);
                break;
        }
    }
}
