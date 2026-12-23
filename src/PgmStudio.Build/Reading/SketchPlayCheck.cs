using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Build.Reading;

/// <summary>What a drawn board and its intent break: the pieces, the ground and its walks, and the seams between them.</summary>
public static class SketchPlayCheck
{
    public static Findings Check(string layoutJson, MapIntent intent)
    {
        return new Findings([
            .. IntentCheck.Check(intent),
            .. StatedPieces.Check(intent),
            .. SketchBoardCheck.Check(layoutJson, intent),
            .. SketchSeamCheck.Check(layoutJson, intent),
        ]);
    }
}
