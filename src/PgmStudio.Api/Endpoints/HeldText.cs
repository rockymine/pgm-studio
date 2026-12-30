using System.Globalization;
using System.Text;
using System.Text.Json;
using fNbt;
using PgmStudio.Build.Builder;
using PgmStudio.Build.Place;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Endpoints;

/// <summary>What every block of a built world holds, one line a block, in words.</summary>
internal static class HeldText
{
    /// <summary>Appends the blocks that hold something, west to east, or nothing where none does.</summary>
    public static void Append(StringBuilder text, BuiltWorld built)
    {
        var tiles = Contents.Tiles(built.World)
            .Select(tile => (Tile: tile, At: BlockTiles.PlaceOf(tile)))
            .OrderBy(held => held.At.X).ThenBy(held => held.At.Z).ThenBy(held => held.At.Y)
            .ToList();
        if (tiles.Count == 0) return;
        text.Append(CultureInfo.InvariantCulture, $"\nholds {tiles.Count}\n");
        foreach (var (tile, at) in tiles)
        {
            var team = built.TeamColoured.Contains(at) ? ", team colour" : "";
            text.Append(CultureInfo.InvariantCulture, $"- {at.X}, {at.Y}, {at.Z}   {Said(tile)}{team}\n");
        }
    }

    private static string Said(NbtCompound tile) => tile.Get<NbtString>("id")!.Value switch
    {
        "Sign" => $"sign {string.Join(" / ", Enumerable.Range(1, 4).Select(line => Line(tile.Get<NbtString>($"Text{line}")!.Value)))}",
        "Skull" => $"head {Picture(tile)}, turned {tile.Get<NbtByte>("Rot")!.Value * 22.5}",
        "Banner" => $"banner {Dye(tile.Get<NbtInt>("Base")!.Value)}{string.Concat(tile.Get<NbtList>("Patterns")!.Cast<NbtCompound>()
            .Select(pattern => $", {pattern.Get<NbtString>("Pattern")!.Value} {Dye(pattern.Get<NbtInt>("Color")!.Value)}"))}",
        _ => $"chest {string.Join(", ", tile.Get<NbtList>("Items")!.Cast<NbtCompound>()
            .Select(item => $"{item.Get<NbtByte>("Count")!.Value} {item.Get<NbtString>("id")!.Value}"))}",
    };

    private static string Dye(int number) => WoolColors.AtDyeDamage(number) ?? number.ToString(CultureInfo.InvariantCulture);

    private static string Line(string json)
    {
        using var read = JsonDocument.Parse(json);
        var root = read.RootElement;
        var looks = new[] { "color", "bold", "italic" }.Where(name => root.TryGetProperty(name, out _))
            .Select(name => name == "color" ? root.GetProperty(name).GetString() : name);
        var said = $"\"{root.GetProperty("text").GetString()}\"";
        return looks.Any() ? $"{said} ({string.Join(" ", looks)})" : said;
    }

    private static string Picture(NbtCompound tile)
    {
        var value = tile.Get<NbtCompound>("Owner")!.Get<NbtCompound>("Properties")!.Get<NbtList>("textures")!
            .Get<NbtCompound>(0).Get<NbtString>("Value")!.Value;
        var url = Encoding.UTF8.GetString(Convert.FromBase64String(value));
        var start = url.LastIndexOf('/') + 1;
        return url[start..url.IndexOf('"', start)];
    }
}
