using System.Globalization;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

internal static class BlockReadings
{
    internal static IEnumerable<Reading>? Laid(Space space, Subject subject, Other? against, int broken)
    {
        if (GroupShare.Laid(space, subject) is not { } blocks) return null;
        var holds = Holding(space, against);
        return Shared(blocks, holds, against, named: [.. blocks.Where(holds)]);
    }

    internal static IEnumerable<Reading>? Beside(Space space, Subject subject, Other? against, int broken)
    {
        if (GroupShare.Beside(space, subject, bare: true) is not { } ring) return null;
        var holds = Holding(space, against);
        var blocks = GroupShare.InsideTheRim(ring, holds, space.Surface);
        return Shared(blocks, holds, against, named: [.. blocks.Where(block => !holds(block))]);
    }

    internal static IEnumerable<Reading>? Under(Space space, Subject subject, Other? against, int broken) =>
        GroupShare.Under(space, subject) is not { } blocks ? null
            : Shared(blocks, Holding(space, against), against, named: [.. blocks.Where(block => !Holding(space, against)(block))]);

    internal static IEnumerable<Reading>? ToneShare(Space space, Subject subject, Other? against, int broken)
    {
        if (subject.Piece is { } piece && space.Record.IsOpenRoom(piece)) return null;
        if (GroupShare.Laid(space, subject) is not { } own || GroupShare.Beside(space, subject, bare: false) is not { } ring
            || GroupShare.ToneShare(own, ring) is not { } share) return null;
        return [new(Value: Math.Round(share, 3), Where: [.. ring.Select(block => block.At)],
            Says: $"{Percent(share)} percent of its tones are those of the ground round it, it is {Listed(own)} on {Listed(ring)}")];
    }

    internal static IEnumerable<Reading>? Height(Space space, Subject subject, Other? against, int broken)
    {
        if (BlockGroups.Named(against?.Word) is not { } group) return BuiltReadings.Height(space, subject, against, broken);
        if (space is not { World: not null, Surface: not null }) return null;
        if (Extent.Runs(space, group) is not { Count: > 0 } runs) return null;
        var high = runs.Where(run => run.Count >= broken).ToList();
        return high.Count > 0
            ? [new(Value: high.Max(run => run.Count), Where: [.. high.Select(run => run.At)], Says: $"{high.Max(run => run.Count)} blocks of {group.Name} over each other, {high.Count} columns past the limit")]
            : [new(Value: runs.Max(run => run.Count))];
    }

    private static IEnumerable<Reading>? Shared(IReadOnlyList<BlockRead> blocks, Func<BlockRead, bool> holds, Other? against, IReadOnlyList<BlockRead> named)
    {
        if (blocks.Count == 0) return null;
        var held = blocks.Count(holds);
        var others = named.GroupBy(block => Blocks.Name(block.Id, block.Data)).OrderByDescending(group => group.Count()).ThenBy(group => group.Key, StringComparer.Ordinal).Take(3).ToList();
        return [new(Value: Math.Round((double)held / blocks.Count, 3), Where: [.. named.Select(block => block.At)],
            Says: $"{held} of {blocks.Count} blocks are {against!.Word}" + (others.Count == 0 ? "" : $", with {string.Join(", ", others.Select(group => $"{group.Count()} {group.Key}"))}"))];
    }

    private static Func<BlockRead, bool> Holding(Space space, Other? against)
    {
        var group = BlockGroups.Named(against?.Word) ?? throw new InvalidOperationException($"the catalogue holds no group '{against?.Word}'");
        if (against!.Whose is null) return block => group.Holds(block.Id, block.Data);
        var dyes = (space.Stated.Teams ?? []).Select(team => WoolColors.DamageOf(team.Color)).ToHashSet();
        return block => group.Holds(block.Id, block.Data) && dyes.Contains(block.Data);
    }

    private static string Listed(IReadOnlyList<BlockRead> blocks) => string.Join(" and ", GroupShare.Tones(blocks)
        .OrderByDescending(tone => tone.Value).ThenBy(tone => tone.Key, StringComparer.Ordinal).Select(tone => $"{Percent(tone.Value)} percent {tone.Key}"));

    private static string Percent(double share) => (share * 100).ToString("0", CultureInfo.InvariantCulture);
}
