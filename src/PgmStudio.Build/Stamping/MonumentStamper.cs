using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.Domain;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

using PgmStudio.World;

namespace PgmStudio.Build.Stamping;

/// <summary>The monument a wool is placed on: a bedrock pedestal, the wool cell over it, a cap, and a sign naming the wool.</summary>
public static class MonumentStamper
{
    /// <summary>The kind of a wool monument's thing.</summary>
    public const string Kind = StampKinds.WoolMonument;

    /// <summary>The part name of the bedrock the wool is placed on.</summary>
    public const string PedestalPart = "pedestal";

    /// <summary>The part name of the block over the wool cell.</summary>
    public const string CapPart = "cap";

    /// <summary>The part name of the sign.</summary>
    public const string SignPart = "sign";

    /// <summary>The thing of the <paramref name="index"/>th monument in the spawn room <paramref name="spawn"/> owns.</summary>
    public static StampId OwnerOf(StampId spawn, int index) =>
        new(Kind, $"{spawn.Unit}:{index.ToString(System.Globalization.CultureInfo.InvariantCulture)}", spawn.Image);

    /// <summary>A monument for <paramref name="woolSlug"/> backing onto <paramref name="wall"/>, its cap stained glass of the wool's colour unless one is given.</summary>
    public static Stamp Monument(string woolSlug, Facing wall, (int Id, int Data)? cap = null)
    {
        var (capId, capData) = cap ?? (Blocks.StainedGlass, BlockColors.BlockDamage(woolSlug));
        var (signDx, signDz) = wall.Inward();
        return new Stamp([
            StampPart.Of(PedestalPart, [(0, 0, 0)], Blocks.Bedrock),
            StampPart.Of(CapPart, [(0, 2, 0)], capId, capData),
            SignBuilder.WallSigns(SignPart, [(signDx, 0, signDz, wall.Opposite(), Label(woolSlug))]),
        ]);
    }

    /// <summary>The cell a monument's wool goes in, read from its pedestal in the record, or null.</summary>
    public static (int X, int Y, int Z)? WoolAt(WorldProvenance record, StampId monument) =>
        record.PartOf(monument, PedestalPart) is { Count: 1 } pedestal && pedestal.Single() is var (cell, courses)
            ? (cell.X, courses.Highest + 1, cell.Z) : null;

    /// <summary>The monument label: <c>Place the / {Colour} (bold) / Wool / here!</c>, coloured per wool.</summary>
    private static IReadOnlyList<SignLine> Label(string slug)
    {
        var chat = SignBuilder.ChatColor(slug);
        return
        [
            new SignLine("Place the"),
            new SignLine(DisplayName(slug), chat, Bold: true),
            new SignLine("Wool", chat),
            new SignLine("here!"),
        ];
    }

    private static string DisplayName(string slug)
        => string.Join(' ', slug.Split('_').Select(word => word.Length == 0 ? word
            : char.ToUpperInvariant(word[0]) + word[1..]));
}
