using System.Text.Json.Nodes;
using PgmStudio.Build.Dressing;
using PgmStudio.Build.Library;

namespace PgmStudio.Build.Stamping;

/// <summary>The loadouts a map's stamped chests hold, by role: the map's own copy where its sketch states one, else the library seed's.</summary>
public sealed class ChestLoadouts(IReadOnlyDictionary<string, IReadOnlyList<ChestItem>> stated)
{
    /// <summary>The sketch member that states a map's loadouts.</summary>
    public const string Member = "loadouts";

    /// <summary>The chest roles a map may state a loadout for.</summary>
    public static readonly string[] Roles = [DefenseChest.Loadout, WoolChests.LowerLoadout, WoolChests.UpperLoadout];

    /// <summary>The seed's loadouts for every role.</summary>
    public static readonly ChestLoadouts Seeded = new(new Dictionary<string, IReadOnlyList<ChestItem>>());

    /// <summary>The stacks a chest of <paramref name="role"/> holds.</summary>
    public IReadOnlyList<ChestItem> Of(string role) =>
        stated.TryGetValue(role, out var items) ? items : SeedFolder.Loadout(role);

    /// <summary>The loadouts a sketch layout states; throws <see cref="DressingParseException"/> for a role or stack it cannot read.</summary>
    public static ChestLoadouts OfSketch(string layoutJson)
    {
        if (JsonNode.Parse(layoutJson) is not JsonObject { } root || root[Member] is not JsonObject roles) return Seeded;
        var read = new Dictionary<string, IReadOnlyList<ChestItem>>(StringComparer.Ordinal);
        foreach (var (role, items) in roles)
        {
            if (Array.IndexOf(Roles, role) < 0)
                throw new DressingParseException($"{Member}.{role}", null, $"names no chest role, not one of {string.Join(", ", Roles)}");
            read[role] = DressingJson.ParseItems(items?.ToJsonString() ?? "null", $"{Member}.{role}");
        }
        return new ChestLoadouts(read);
    }
}
