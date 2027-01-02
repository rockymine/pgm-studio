using System.Text.RegularExpressions;
using PgmStudio.Build.Place;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>Refuses contents no block of a recipe can hold, and figures the game cannot stand.</summary>
public static partial class ContentsCheck
{
    /// <summary>The pattern codes a banner takes.</summary>
    public static readonly IReadOnlyList<string> Patterns = [.. BannerPatterns.All.Select(pattern => pattern.Code)];

    private const string Team = "team";

    private static readonly IReadOnlyList<string> ChatColors = [.. ChatColorWords.All.TakeWhile(name => name != "magic")];

    [GeneratedRegex("^[0-9a-f]{20,64}$")]
    private static partial Regex PictureName();

    /// <summary>Whether <paramref name="head"/> is shaped as the hash of a picture.</summary>
    public static bool IsPicture(string? head) => head is not null && PictureName().IsMatch(head);

    /// <summary>The field of a banner pattern no banner takes and what is wrong with it, or null.</summary>
    public static (string Field, string Problem)? Fault(BannerPattern pattern) => pattern switch
    {
        _ when !Patterns.Contains(pattern.Pattern) => (".pattern", $"is '{pattern.Pattern}', not one of {string.Join(", ", Patterns)}"),
        _ => DyeFault(pattern.Color) is { } problem ? (".color", problem) : null,
    };

    private static string? DyeFault(string? color) => color is not null && (color == Team || WoolColors.IsColor(color))
        ? null : $"is '{color}', not {Team} or one of {string.Join(", ", WoolColors.All)}";

    /// <summary>The field of a stack's dye or head its item cannot take and what is wrong with it, or null.</summary>
    public static (string Field, string Problem)? Fault(ChestItem item)
    {
        var name = GameItems.Bare(item.Item);
        if (item.Color is { } color)
        {
            if (!name.StartsWith("leather_", StringComparison.Ordinal)) return (".color", $"is stated on '{name}', and only leather is dyed");
            if (color != Team && !HexColour().IsMatch(color)) return (".color", $"is '{color}', not {Team} or a colour as #rrggbb");
        }
        if (item.Head is { } head)
        {
            if (name != "skull") return (".head", $"is stated on '{name}', and only a `skull` takes a picture");
            if (!IsPicture(head)) return (".head", "is not the hash of a picture on Minecraft's texture server");
        }
        return null;
    }

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex HexColour();

    /// <summary>Throws <see cref="DressingParseException"/> naming the entry and the block it does not fit.</summary>
    public static void Check(BlocksRecipe recipe, string subject)
    {
        var placed = new HashSet<(int, int, int)>();
        for (var index = 0; index < recipe.Parts.Count; index++)
        {
            var part = recipe.Parts[index];
            var blocks = part.Cells.Where(row => row.Id != Blocks.Air).ToDictionary(row => (row.At.X, row.At.Y, row.At.Z));
            for (var entry = 0; entry < (part.Contents?.Count ?? 0); entry++)
            {
                var field = $"parts[{index}].contents[{entry}]";
                var held = part.Contents![entry]
                    ?? throw new DressingParseException(subject, field, "is null");
                if (held.Place is not { } at)
                    throw new DressingParseException(subject, $"{field}.at", "states no place as [x, y, z]");
                var named = $"[{at.X}, {at.Y}, {at.Z}]";
                if (!blocks.TryGetValue(at, out var row))
                    throw new DressingParseException(subject, $"{field}.at", $"is {named}, where the part '{part.Name}' states no block");
                if (!placed.Add(at))
                    throw new DressingParseException(subject, $"{field}.at", $"is {named}, the block of another entry");
                Fits(held, row, named, field, subject);
            }
            for (var at = 0; at < (part.Stands?.Count ?? 0); at++)
                Stand(part.Stands![at], $"parts[{index}].stands[{at}]", subject);
        }
    }

    private static void Stand(ArmourStand? stand, string field, string subject)
    {
        if (stand is null) throw new DressingParseException(subject, field, "is null");
        if (!Triple(stand.At))
            throw new DressingParseException(subject, $"{field}.at", "states no place as [x, y, z]");
        foreach (var (limb, angles) in stand.Pose ?? new Dictionary<string, IReadOnlyList<double>>())
        {
            if (!StandEntities.Limbs.Any(one => one.Stated == limb))
                throw new DressingParseException(subject, $"{field}.pose.{limb}",
                    $"is no limb, not one of {string.Join(", ", StandEntities.Limbs.Select(one => one.Stated))}");
            if (!Triple(angles)) throw new DressingParseException(subject, $"{field}.pose.{limb}", "states no three angles in degrees");
        }
        if (stand.Name is { } name) Line(name, $"{field}.name", subject);
        foreach (var (slot, item) in new[] { ("hand", stand.Hand), ("head", stand.Head), ("chest", stand.Chest), ("legs", stand.Legs), ("feet", stand.Feet) })
            if (item is not null) Worn(item, slot, $"{field}.{slot}", subject);
    }

    private static bool Triple(IReadOnlyList<double>? numbers) => numbers is { Count: 3 } && numbers.All(double.IsFinite);

    private static void Worn(ChestItem item, string slot, string field, string subject)
    {
        if (!GameItems.Has(item.Item))
            throw new DressingParseException(subject, $"{field}.item", $"is '{item.Item}', which is no item of the game");
        var name = GameItems.Bare(item.Item);
        var fits = slot switch
        {
            "head" => name.EndsWith("_helmet", StringComparison.Ordinal) || name == "skull" || GameItems.IsBlock(name),
            "chest" => name.EndsWith("_chestplate", StringComparison.Ordinal),
            "legs" => name.EndsWith("_leggings", StringComparison.Ordinal),
            "feet" => name.EndsWith("_boots", StringComparison.Ordinal),
            _ => true,
        };
        if (!fits) throw new DressingParseException(subject, $"{field}.item", $"is '{name}', which does not fit the slot");
        if (item.Slot is not null) throw new DressingParseException(subject, $"{field}.slot", "is stated, and only a chest has slots");
        if (item.Count != 1) throw new DressingParseException(subject, $"{field}.count", "is stated, and a figure takes one");
        if (item.Enchantments.Any(one => Enchantments.IdOf(one.Name) is null || one.Level < 1))
            throw new DressingParseException(subject, $"{field}.enchantments", "names no enchantment of the game at a level of 1 or more");
        if (Fault(item) is var (tail, problem)) throw new DressingParseException(subject, field + tail, problem);
    }

    private static void Fits(BlockContents held, BlockRow row, string named, string field, string subject)
    {
        var (kind, takes) = row.Id switch
        {
            Blocks.StandingSign or Blocks.WallSign => ("sign", new[] { "lines" }),
            Blocks.MobHead => ("head", ["head", "turn"]),
            Blocks.StandingBanner or Blocks.WallBanner => ("banner", ["color", "patterns"]),
            Blocks.Chest or Blocks.TrappedChest => ("chest", ["items"]),
            _ => ("block", []),
        };
        var stated = new (string Field, bool Stated)[]
        {
            ("lines", held.Lines is not null), ("head", held.Head is not null), ("turn", held.Turn is not null),
            ("color", held.Color is not null), ("patterns", held.Patterns is not null), ("items", held.Items is not null),
        };
        foreach (var (name, _) in stated.Where(one => one.Stated && !takes.Contains(one.Field)))
            throw new DressingParseException(subject, $"{field}.{name}",
                takes.Length == 0 ? $"is stated at {named}, where the block is id {row.Id}, which holds nothing"
                    : $"is stated at {named}, where the block is a {kind} of id {row.Id}, which takes {string.Join(" and ", takes.Select(one => $"`{one}`"))}");
        if (takes.Length == 0)
            throw new DressingParseException(subject, field, $"is stated at {named}, where the block is id {row.Id}, which holds nothing");

        switch (kind)
        {
            case "sign": Lines(held, field, subject); break;
            case "head": Head(held, row, named, field, subject); break;
            case "banner": Cloth(held, field, subject); break;
            default:
                DressingJson.CheckedItems(held.Items ?? throw new DressingParseException(subject, $"{field}.items", "is not stated"),
                    $"{subject}, `{field}`,");
                break;
        }
    }

    private static void Lines(BlockContents held, string field, string subject)
    {
        if (held.Lines is not { } lines) throw new DressingParseException(subject, $"{field}.lines", "is not stated");
        if (lines.Count > 4) throw new DressingParseException(subject, $"{field}.lines", $"holds {lines.Count} lines, and a sign holds 4");
        for (var at = 0; at < lines.Count; at++) Line(lines[at], $"{field}.lines[{at}]", subject);
    }

    private static void Line(SignLine line, string field, string subject)
    {
        if (line.Text is null) throw new DressingParseException(subject, $"{field}.text", "is not stated");
        if (line.Color is { } color && color != Team && !ChatColors.Contains(color.Replace(' ', '_')))
            throw new DressingParseException(subject, $"{field}.color", $"is '{color}', not {Team} or one of {string.Join(", ", ChatColors)}");
    }

    private static void Head(BlockContents held, BlockRow row, string named, string field, string subject)
    {
        if (!IsPicture(held.Head))
            throw new DressingParseException(subject, $"{field}.head", "is not the hash of a picture on Minecraft's texture server");
        if (held.Turn is not { } turn) return;
        if (row.Data != 1)
            throw new DressingParseException(subject, $"{field}.turn",
                $"is stated at {named}, where the head hangs on a wall with data {row.Data} and looks the way that states");
        if (turn is < 0 or >= 360 || turn % 22.5 != 0)
            throw new DressingParseException(subject, $"{field}.turn", $"is {turn}, not 0 to 337.5 in steps of 22.5");
    }

    private static void Cloth(BlockContents held, string field, string subject)
    {
        if (held.Color is { } color) Dye(color, $"{field}.color", subject);
        for (var at = 0; at < (held.Patterns?.Count ?? 0); at++)
            if (Fault(held.Patterns![at]) is var (tail, problem))
                throw new DressingParseException(subject, $"{field}.patterns[{at}]{tail}", problem);
    }

    private static void Dye(string color, string field, string subject)
    {
        if (DyeFault(color) is { } problem) throw new DressingParseException(subject, field, problem);
    }
}
