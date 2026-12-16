using PgmStudio.World;
using PgmStudio.Geom.Relief;

namespace PgmStudio.Build.Sketch;

/// <summary>One carve of a layout's stack and its build step, named <c>carve &lt;id&gt;</c> (<see cref="StageNames"/>).</summary>
public sealed record StagedCarve(string Stage, CarveSpec Cut);
