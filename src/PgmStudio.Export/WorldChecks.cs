using PgmStudio.Criteria;
using PgmStudio.Build.Builder;
using PgmStudio.Build;
using PgmStudio.Measures;
using PgmStudio.World;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Dressing;
using PgmStudio.Build.Painting;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Stamping;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Export;

/// <summary>The check of a built world (<see cref="CheckStation.World"/>) that is no criterion yet.</summary>
public static class WorldChecks
{
    /// <summary><b><c>DR-CUT</c> — a building or a boulder stands whole</b>: every block its stamp sets is in the
    /// finished world as stated, at every image, whatever came after it. One finding per image that lacks a block,
    /// with how many and the first.</summary>
    [Check(CheckStation.World, Gate = "a building or a boulder stands whole", Order = 9)]
    public static IEnumerable<Finding> PropsStandWhole(BuiltWorld built)
    {
        foreach (var stamp in built.Dressing.WholeStamps)
        {
            var missing = stamp.Missing(built.World).ToList();
            if (missing.Count == 0) continue;
            var kind = stamp.Owner.Kind == PieceKinds.House ? "building" : stamp.Owner.Kind;
            yield return new Finding(DressingRules.PropCut,
                $"{kind} '{stamp.Owner.Unit}' has {Wording.Count(missing.Count, "block", "blocks")} of its "
                + $"{stamp.Blocks.Count} missing against its stamp, first at ({missing[0].X}, {missing[0].Y}, {missing[0].Z})",
                Severity: null, Field: "dressing.props", Subjects: [stamp.Owner.Unit]) { Blocks = FoundBlocks.Of([.. missing.Select(block => (block.X, block.Y, block.Z))]) };
        }
    }
}
