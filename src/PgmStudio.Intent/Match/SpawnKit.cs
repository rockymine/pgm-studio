using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Intent;

/// <summary>One stack of blocks the spawn kit hands out.</summary>
/// <param name="Material">The material as PGM names it, with any data after a colon.</param>
/// <param name="Amount">How many blocks.</param>
/// <param name="TeamColour">Whether the blocks take the team's colour.</param>
public sealed record KitStack(string Material, int Amount, bool TeamColour = false);

/// <summary>The blocks a player spawns with.</summary>
public static class SpawnKit
{
    /// <summary>The id of the kit a player spawns with.</summary>
    public const string Id = "spawn-kit";

    /// <summary>How many of each material a map of <see cref="BuildModes.Only"/> hands out.</summary>
    public const int Stack = 64;

    private static readonly IReadOnlyList<KitStack> Usual = [new("wood", Stack), new("stained clay", Stack / 2, TeamColour: true)];

    /// <summary>The spawn kit <paramref name="intent"/> states, or null where the studio writes its own.</summary>
    public static KitIntent? Of(MapIntent intent) => intent.Kits?.FirstOrDefault(kit => kit.Id == Id);

    /// <summary>The stacks handed out on the map of <paramref name="intent"/>, built on as <paramref name="build"/> states.</summary>
    public static IReadOnlyList<KitStack> Blocks(MapIntent intent, BuildIntent? build) =>
        Of(intent) is { } stated
            ? [.. stated.Items.Where(item => BuiltWith.Is(item.Material)).Select(item => new KitStack(item.Material, item.Amount, item.TeamColor))]
            : (build?.ModeFor(intent) ?? BuildModes.Void) switch
        {
            BuildModes.Never => [],
            BuildModes.Only => [.. build!.Materials.Select(material => new KitStack(material, Stack))],
            _ => Usual,
        };
}
