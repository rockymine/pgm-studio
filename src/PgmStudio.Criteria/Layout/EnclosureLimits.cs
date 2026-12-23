using PgmStudio.Vocabulary;

namespace PgmStudio.Criteria;

/// <summary>The sizes of an enclosure, each a limit in blocks.</summary>
public static class EnclosureLimits
{
    /// <summary>How wide the void beside the floor is.</summary>
    public static readonly Limit Void = Limit.Exactly("void width", 3, MeasureUnit.Blocks);

    /// <summary>How wide the fill round floor and void is.</summary>
    public static readonly Limit Fill = Limit.Exactly("fill width", 2, MeasureUnit.Blocks);

    /// <summary>How wide the bedrock ring round the fill is.</summary>
    public static readonly Limit Bedrock = Limit.Exactly("bedrock width", 1, MeasureUnit.Blocks);

    /// <summary>How far the shared roof stands over the highest floor under it; the least where a shape states none.</summary>
    public static readonly Limit Clearance = Limit.Least("clearance", 13, MeasureUnit.Blocks);

    /// <summary>How far a lower roof stands over the floor of the shape that states it.</summary>
    public static readonly Limit LowerClearance = Limit.Least("lower clearance", 3, MeasureUnit.Blocks);

    /// <summary>The clearance over a wool room on the floor whose shell states no height.</summary>
    public static readonly Limit ShellClearance = Limit.Exactly("shell clearance", 8, MeasureUnit.Blocks);

    /// <summary>How deep the ground over the roof's slab is at least; the greatest where a shape states none.</summary>
    public static readonly Limit Cover = new("cover", 1, 2, MeasureUnit.Blocks);

    /// <summary>How far the lip hangs from the roof; the greatest where an entry states none.</summary>
    public static readonly Limit Lip = new("lip height", 2, 3, MeasureUnit.Blocks);

    /// <summary>How many blocks a flight bridges, up or down.</summary>
    public static readonly Limit Rise = new("rise", 1, 7, MeasureUnit.Blocks);

    /// <summary>How long a tread is along the flight.</summary>
    public static readonly Limit Tread = Limit.Exactly("tread length", 2, MeasureUnit.Blocks);

    /// <summary>How long the flat entry plate is along the flight; the least where an entry states none.</summary>
    public static readonly Limit Plate = Limit.Least("plate length", 10, MeasureUnit.Blocks);

    /// <summary>How wide a cheek wall is across the flight.</summary>
    public static readonly Limit Cheek = Limit.Exactly("cheek width", 3, MeasureUnit.Blocks);

    /// <summary>How far a level cheek wall stands over the last tread, where an entry states it.</summary>
    public static readonly Limit CheekHeight = Limit.Least("cheek height", 1, MeasureUnit.Blocks);

    /// <summary>The limits of each role an enclosure has, by its <see cref="LayoutRoles"/> word.</summary>
    public static readonly IReadOnlyDictionary<string, IReadOnlyList<Limit>> ByRole = new Dictionary<string, IReadOnlyList<Limit>>
    {
        [LayoutRoles.OriginFloor] = [Void, Fill, Bedrock, Clearance, LowerClearance, ShellClearance, Cover],
        [LayoutRoles.Entry] = [Lip, Rise, Tread, Plate, Cheek, CheekHeight],
    };
}
