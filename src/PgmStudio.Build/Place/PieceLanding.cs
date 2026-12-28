using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Place;

/// <summary>What of a piece came to stand where it wanted to.</summary>
/// <param name="World">The world with the piece in it.</param>
/// <param name="Wanted">Every place it wanted.</param>
/// <param name="Landed">The places it holds.</param>
public sealed record PieceLanding(IBlockSource World, IReadOnlyList<BlockPlace> Wanted, IReadOnlySet<BlockPlace> Landed)
{
    /// <summary>How many of its blocks did not land.</summary>
    public int Blocked => Wanted.Count - Landed.Count;

    /// <summary>How many landed blocks have lost the way to its feet.</summary>
    public int Severed { get; } = Wanted.Count == Landed.Count ? 0 : Cutoff(World, Wanted.ToHashSet(), Landed);

    /// <summary>The report on the copy that was cut the most, or null where each is nearly whole.</summary>
    public static Finding? Cut(PieceId piece, IEnumerable<PieceLanding> copies)
    {
        var worst = copies.OrderByDescending(copy => copy.Severed).ThenByDescending(copy => copy.Blocked).First();
        var broken = new List<string>();
        if (worst.Severed >= PieceLimits.ClipSevered)
            broken.Add($"{Wording.Count(worst.Severed, "block", "blocks")} cut off from its feet, at least {PieceLimits.ClipSevered}");
        if (worst.Blocked > 0 && worst.Blocked >= worst.Wanted.Count * PieceLimits.ClipBlockedShare)
            broken.Add($"{worst.Blocked} of its {worst.Wanted.Count} blocks inside something already standing, "
                       + $"at least {(int)Math.Round(PieceLimits.ClipBlockedShare * 100)} percent");
        if (broken.Count == 0) return null;
        var at = worst.Wanted.First(place => !worst.Landed.Contains(place));
        return new Finding(DressingRules.PieceCut, $"{piece.Kind} '{piece.Unit}' has {string.Join(" and ", broken)}, first stopped at ({at.X}, {at.Y}, {at.Z}), "
            + $"with {Wording.Count(worst.Landed.Count, "block", "blocks")} in the world", Severity: null, Subjects: [piece.Unit]);
    }

    private static int Cutoff(IBlockSource world, IReadOnlySet<BlockPlace> wanted, IReadOnlySet<BlockPlace> landed)
    {
        var (whole, left) = (Footed(world, wanted), Footed(world, landed));
        return whole.Count(block => landed.Contains(block) && !left.Contains(block));
    }

    private static HashSet<BlockPlace> Footed(IBlockSource world, IReadOnlySet<BlockPlace> body)
    {
        var held = body.Where(block => block with { Y = block.Y - 1 } is var under && !body.Contains(under) && under.Y >= 0
            && !BlockRead.Of(world, under.X, under.Y, under.Z).IsAir).ToHashSet();
        return [.. BlockMass.Reached(held, next => body.Contains(next) && held.Add(next))];
    }
}
