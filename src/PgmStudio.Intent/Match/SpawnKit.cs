using PgmStudio.Vocabulary;

namespace PgmStudio.Intent;

/// <summary>One stack of blocks the spawn kit hands out.</summary>
/// <param name="Material">The material as PGM names it, with any data after a colon.</param>
/// <param name="Amount">How many blocks.</param>
/// <param name="TeamColour">Whether the blocks take the team's colour.</param>
public sealed record KitStack(string Material, int Amount, bool TeamColour = false);

/// <summary>The blocks a player spawns with.</summary>
public static class SpawnKit
{
    /// <summary>How many of each material a map of <see cref="BuildModes.Only"/> hands out.</summary>
    public const int Stack = 64;

    private static readonly IReadOnlyList<KitStack> Usual = [new("wood", Stack), new("stained clay", Stack / 2, TeamColour: true)];

    /// <summary>The stacks handed out on the map of <paramref name="intent"/>, built on as <paramref name="build"/> states.</summary>
    public static IReadOnlyList<KitStack> Blocks(MapIntent intent, BuildIntent? build) =>
        (build?.ModeFor(intent) ?? BuildModes.Void) switch
        {
            BuildModes.Never => [],
            BuildModes.Only => [.. build!.Materials.Select(material => new KitStack(material, Stack))],
            _ => Usual,
        };
}
