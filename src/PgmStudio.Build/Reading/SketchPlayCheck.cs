using PgmStudio.Build.Place;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>What a drawn board and its intent break: the pieces, the ground and its walks, and the seams between them.</summary>
public static class SketchPlayCheck
{
    public static Findings Check(string layoutJson, MapIntent intent)
    {
        var rules = DressingScope.RulesOf(layoutJson);
        intent = GoalRecipes.Resolved(intent, layoutJson);
        return new Findings([
            .. IntentCheck.Check(intent),
            .. StatedPieces.Check(intent, rules),
            .. FieldCheck.Of(KitFields.Rows, intent),
            .. SketchBoardCheck.Check(layoutJson, intent),
            .. SketchSeamCheck.Check(layoutJson, intent),
        ]);
    }
}
