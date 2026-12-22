using PgmStudio.Build.Lay;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Builder;

/// <summary>Runs the piece list through the operation table.</summary>
public static class BuildLoop
{
    /// <summary>Opens a stage in the log and builds its pieces in the order they are listed.</summary>
    /// <param name="site">The site they are built on.</param>
    /// <param name="stage">The stage, a <see cref="BuildStages"/> word.</param>
    /// <param name="among">Which of its pieces, or null for all.</param>
    public static void Run(BuildSite site, string stage, Func<Piece, bool>? among = null)
    {
        site.Log.Stage = stage;
        if (stage == BuildStages.Fluids) FluidOperations.StackWater(site.Dressing);
        foreach (var copies in PropCopies.Runs(site.Map.Pieces.Where(piece => OperationTable.Of(piece).Stage == stage && among?.Invoke(piece) != false)))
            OperationTable.Of(copies[0]).Run(site, copies);
    }
}
