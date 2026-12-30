using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Place;

/// <summary>The checked fields of the kits a map states.</summary>
public static class KitFields
{
    private const string Document = "intent";

    /// <summary>What PGM cannot read in a stated kit, refused at its field.</summary>
    public static IReadOnlyList<FieldRow<MapIntent>> Rows =>
    [
        new FieldRow<MapIntent, string?>(Document, "kits[].id", "id", RequestRules.Unreadable, Severity.Refusal,
            new TextThat("an id of its own in letters, digits, `-` and `_`", id => id.Length > 0 && id.All(sign => char.IsAsciiLetterOrDigit(sign) || sign is '-' or '_')),
            intent => KitsOf(intent).Select(entry => new FieldPlace<string?>($"{entry.Where}.id",
                intent.Kits!.Count(kit => kit.Id == entry.Kit.Id) > 1 ? $"{entry.Kit.Id} twice" : entry.Kit.Id, $"kit '{entry.Kit.Id}'", [entry.Kit.Id])), MustState: true),
        new FieldRow<MapIntent, double?>(Document, "kits[].maxHealth", "max health", RequestRules.Unreadable, Severity.Refusal,
            new NumberIn("half hearts", Least: 0, Above: true),
            intent => KitsOf(intent).Select(entry => new FieldPlace<double?>($"{entry.Where}.maxHealth", entry.Kit.MaxHealth, $"kit '{entry.Kit.Id}'", [entry.Kit.Id]))),
        Of("material", "material", new TextThat("a block or an item of Minecraft 1.8", Items.Is), item => [item.Material]),
        Of("enchantments[].name", "enchantment", new WordOf(Enchantments.Names, name => Enchantments.IdOf(name) is not null), item => item.Enchantments.Select(one => one.Name)),
        OfNumber("amount", "amount", new NumberIn("items", 1, 64), item => item.Amount),
        OfNumber("slot", "slot", new NumberIn("", 0, 35), item => item.Slot),
        new FieldRow<MapIntent, string?>(Document, "kits[].effects[].type", "effect", RequestRules.Unreadable, Severity.Refusal, new WordOf(PotionEffects.All, PotionEffects.Is),
            intent => KitsOf(intent).SelectMany(entry => entry.Kit.Effects.Select((effect, at) =>
                new FieldPlace<string?>($"{entry.Where}.effects[{at}].type", effect.Type, $"kit '{entry.Kit.Id}'", [entry.Kit.Id])))),
        new FieldRow<MapIntent, string?>(Document, "kits[].gameMode", "game mode", RequestRules.Unreadable, Severity.Refusal, new WordOf(["survival", "adventure", "creative", "spectator"]),
            intent => KitsOf(intent).Select(entry => new FieldPlace<string?>($"{entry.Where}.gameMode", entry.Kit.GameMode, $"kit '{entry.Kit.Id}'", [entry.Kit.Id]))),
    ];

    private static FieldRow<MapIntent> Of(string field, string noun, FieldTakes<string?> takes, Func<KitItemIntent, IEnumerable<string?>> read) =>
        new FieldRow<MapIntent, string?>(Document, $"kits[].items[].{field}", noun, RequestRules.Unreadable, Severity.Refusal, takes,
            intent => Stacks(intent).SelectMany(entry => read(entry.Stack).Select(value => new FieldPlace<string?>($"{entry.Where}.{field}", value, $"kit '{entry.Kit}'", [entry.Kit]))));

    private static FieldRow<MapIntent> OfNumber(string field, string noun, FieldTakes<double?> takes, Func<KitItemIntent, double?> read) =>
        new FieldRow<MapIntent, double?>(Document, $"kits[].items[].{field}", noun, RequestRules.Unreadable, Severity.Refusal, takes,
            intent => Stacks(intent).Select(entry => new FieldPlace<double?>($"{entry.Where}.{field}", read(entry.Stack), $"kit '{entry.Kit}'", [entry.Kit])));

    private static IEnumerable<(KitIntent Kit, string Where)> KitsOf(MapIntent intent) =>
        (intent.Kits ?? []).Select((kit, at) => (kit, $"kits[{at}]"));

    private static IEnumerable<(string Kit, KitItemIntent Stack, string Where)> Stacks(MapIntent intent) =>
        from entry in KitsOf(intent)
        from stack in entry.Kit.Items.Select((item, at) => (Item: item, Slot: $"items[{at}]"))
            .Concat(entry.Kit.Worn.Select(piece => (piece.Item, piece.Slot)))
        select (entry.Kit.Id, stack.Item, $"{entry.Where}.{stack.Slot}");
}
