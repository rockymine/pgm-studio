using PgmStudio.Build.Place;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>What the reader finds in the stored documents of a map.</summary>
public static class DocumentCheck
{
    /// <summary>What the documents break for a match: the pieces, the ground and its walks.</summary>
    /// <param name="documents">The documents, of which the layout may be missing.</param>
    public static Findings Play(MapDocuments documents) => documents switch
    {
        { Intent: { } intent, LayoutJson: { } layout } => SketchPlayCheck.Check(layout, intent),
        { Intent: { } intent } => IntentCheck.Check(intent).And(StatedPieces.Check(intent)).And(FieldCheck.Of(KitFields.Rows, intent)),
        _ => Findings.None,
    };

    /// <summary>What the documents say that is not built as stated: rooms, regions, materials, drawing and paint.</summary>
    /// <param name="documents">The documents, any of which may be missing.</param>
    public static Findings Statements(MapDocuments documents)
    {
        var intent = documents.Intent is { } stated ? GoalRecipes.Resolved(stated, documents.LayoutJson) : null;
        if (documents.LayoutJson is not { } layout)
            return intent is null ? Findings.None : RoomCheck.Check(intent, RoomShells.BuiltIn);
        return new([
            .. intent is null ? Findings.None : RoomCheck.Check(intent, RoomStyleScope.StylesOf(layout), WoolDoors.Over(layout, intent), DressingScope.RulesOf(layout)),
            .. intent is null ? Findings.None : SketchMeasures.Check(layout, intent),
            .. MaterialCheck.Check(layout),
            .. SketchLayoutCheck.Judge(layout),
            .. TerrainThemeScope.HeldToNothing(documents),
            .. PieceOutlineFields.Complaints(layout),
            .. ContentsFields.Complaints(layout),
        ]);
    }
}
