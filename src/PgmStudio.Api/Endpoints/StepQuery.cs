using PgmStudio.Build.Reading;

namespace PgmStudio.Api.Endpoints;

/// <summary>The <c>step</c> query word the posted ground reads share: how far down the modifier stack the ground
/// is read.</summary>
internal static class StepQuery
{
    public static readonly QueryWord Word = new("step",
        "Read the bare ground after the first N modifiers that are not switched off, before its fixes; 0 is the shapes alone. "
        + "Absent, or the count of them all, reads it finished.", Min: 0);

    /// <summary>The ground of the posted layout after <paramref name="step"/> modifiers, or null where that is the whole stack.</summary>
    public static StagedGround? Ground(string layoutJson, int? step) =>
        step is { } asked && StagedGround.MovesThrough(layoutJson, Math.Max(0, asked)) is { } moves ? StagedGround.After(layoutJson, moves) : null;
}
