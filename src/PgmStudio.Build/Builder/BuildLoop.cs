using PgmStudio.Build.Place;
using PgmStudio.Build.Lay;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Builder;

/// <summary>Runs the piece list through the operation table.</summary>
public static class BuildLoop
{
    /// <summary>Builds the pieces of a stage in the order they are listed.</summary>
    /// <param name="site">The site they are built on.</param>
    /// <param name="stage">The stage, a <see cref="BuildStages"/> word.</param>
    public static void Run(BuildSite site, string stage)
    {
        site.Log.Stage = stage;
        foreach (var copies in PieceCopies.Runs(site.Map.Pieces.Where(piece => OperationTable.StageOf(piece) == stage), piece => OperationTable.Of(piece).Run))
            OperationTable.Of(copies[0]).Run(site, copies);
        site.Close(stage);
    }
}
