using PgmStudio.Build.Place;
using PgmStudio.Build.Lay;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Builder;

/// <summary>Runs the piece list through the operation table.</summary>
public static class BuildLoop
{
    /// <summary>Builds the pieces of a stage in the order they are listed; false where the build ends in it.</summary>
    /// <param name="site">The site they are built on.</param>
    /// <param name="stage">The stage, a <see cref="BuildStages"/> word.</param>
    public static bool Run(BuildSite site, string stage)
    {
        var last = site.Map.Options.StopAfter;
        site.Log.Stage = stage;
        foreach (var copies in PropCopies.Runs(site.Map.Pieces.Where(piece => OperationTable.StageOf(piece) == stage), piece => OperationTable.Of(piece).Run))
        {
            OperationTable.Of(copies[0]).Run(site, copies);
            if (last != GroundMove.NameOf(copies[0].Id.Kind, copies[0].Id.Unit)) continue;
            site.Close(stage);
            return false;
        }
        site.Close(stage);
        return last != stage;
    }
}
