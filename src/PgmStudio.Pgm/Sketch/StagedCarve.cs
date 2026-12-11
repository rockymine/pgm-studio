using PgmStudio.Geom.Relief;

namespace PgmStudio.Pgm.Sketch;

/// <summary>One carve of a layout's stack and the step of the build record it is filed under:
/// <c>carve &lt;id&gt;</c>, the id of the Tunnel, Chamber or Shaft that states it, or its place among the carves where
/// it states none, counted where an id repeats (<see cref="StageNames"/>). Each carve is a step of its own, so the
/// record says which carve emptied a block.</summary>
public sealed record StagedCarve(string Stage, CarveSpec Cut)
{
    /// <summary>What every carve's step name starts with.</summary>
    public const string Prefix = "carve ";
}
