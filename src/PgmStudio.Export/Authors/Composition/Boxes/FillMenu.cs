using PgmStudio.Build.Composition;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Authors.Composition;

/// <summary>The forms a box of each role is filled with.</summary>
public static class FillMenu
{
    private static readonly IReadOnlyList<CompoundForm> Wool =
    [
        CompoundForm.I, CompoundForm.L, CompoundForm.Z, CompoundForm.U, CompoundForm.H, CompoundForm.Donut, CompoundForm.Clamp,
    ];

    private static readonly IReadOnlyList<CompoundForm> Spawn = [CompoundForm.I, CompoundForm.L];

    private static readonly IReadOnlyList<CompoundForm> Hub =
    [
        CompoundForm.I, CompoundForm.L, CompoundForm.U, CompoundForm.Donut, CompoundForm.P, CompoundForm.DoubleHole, CompoundForm.G,
    ];

    private static readonly IReadOnlyList<CompoundForm> FrontLine = [CompoundForm.I, CompoundForm.L, CompoundForm.U];

    /// <summary>The forms a box of <paramref name="role"/> is filled with; a draw picks by index, so the order decides boards.</summary>
    public static IReadOnlyList<CompoundForm> For(string role) => role switch
    {
        TeamRoles.Wool => Wool,
        TeamRoles.Spawn => Spawn,
        TeamRoles.Hub => Hub,
        TeamRoles.FrontLine => FrontLine,
        _ => [],
    };
}
