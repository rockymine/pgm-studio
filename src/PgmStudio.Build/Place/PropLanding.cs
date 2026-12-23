using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>What of a prop came to stand where it wanted to.</summary>
/// <param name="World">The world with the prop in it.</param>
/// <param name="Wanted">Every place it wanted.</param>
/// <param name="Landed">The places it holds.</param>
public sealed record PropLanding(IBlockSource World, IReadOnlyList<BlockPlace> Wanted, IReadOnlySet<BlockPlace> Landed)
{
    /// <summary>How many of its blocks did not land.</summary>
    public int Blocked => Wanted.Count - Landed.Count;

    /// <summary>How many landed blocks have lost the way to its feet.</summary>
    public int Severed { get; } = Wanted.Count == Landed.Count ? 0 : Cutoff(World, Wanted.ToHashSet(), Landed);

    /// <summary>The report on the copy that was cut the most, or null where each is nearly whole.</summary>
    public static Finding? Cut(PieceId prop, IEnumerable<PropLanding> copies)
    {
        var worst = copies.OrderByDescending(copy => copy.Severed).ThenByDescending(copy => copy.Blocked).First();
        var broken = new List<string>();
        if (worst.Severed >= DressingLimits.ClipSevered)
            broken.Add($"{Wording.Count(worst.Severed, "block", "blocks")} cut off from its feet, at least {DressingLimits.ClipSevered}");
        if (worst.Blocked > 0 && worst.Blocked >= worst.Wanted.Count * DressingLimits.ClipBlockedShare)
            broken.Add($"{worst.Blocked} of its {worst.Wanted.Count} blocks inside something already standing, "
                       + $"at least {(int)Math.Round(DressingLimits.ClipBlockedShare * 100)} percent");
        if (broken.Count == 0) return null;
        var at = worst.Wanted.First(place => !worst.Landed.Contains(place));
        return new Finding(DressingRules.PropCut, $"{prop.Kind} '{prop.Unit}' has {string.Join(" and ", broken)}, first stopped at ({at.X}, {at.Y}, {at.Z}), "
            + $"with {Wording.Count(worst.Landed.Count, "block", "blocks")} in the world", Severity: null, Subjects: [prop.Unit]);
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
        var frontier = new Queue<BlockPlace>(held);
        while (frontier.TryDequeue(out var at))
            foreach (var next in BlockStep.Faces.Select(face => face.From(at)))
                if (body.Contains(next) && held.Add(next)) frontier.Enqueue(next);
        return held;
    }
}
