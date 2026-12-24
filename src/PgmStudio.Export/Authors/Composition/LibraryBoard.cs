using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Authors.Composition;

/// <summary>One board of the Generator's library as it is composed, before it is stored.</summary>
/// <param name="Request">What was asked of the composer.</param>
/// <param name="Stages">The composed board, step by step.</param>
/// <param name="Sketch">The layout and the intent it is handed over as.</param>
/// <param name="Forms">The forms its team unit was built of.</param>
/// <param name="Complaints">The complaints about its ground.</param>
public sealed record LibraryBoard(
    ComposeRequest Request, ComposedStages Stages, ComposedSketch Sketch, StructureSummary Forms, IReadOnlyList<Finding> Complaints)
{
    /// <summary>The symmetries the library holds.</summary>
    public static readonly string[] Symmetries = [SymmetryModes.Rot180, SymmetryModes.MirrorZ];

    /// <summary>The team count the library is composed for.</summary>
    public const int Teams = 2;

    /// <summary>The library board for <paramref name="band"/>, <paramref name="symmetry"/> and
    /// <paramref name="seed"/>, or null where that seed composes nothing.</summary>
    public static LibraryBoard? Compose(string band, string symmetry, ulong seed)
    {
        var request = new ComposeRequest(SizeBands.Players(band).Low, Teams, FoldModes.Asked(symmetry), seed, ComposeRequest.DefaultCell);
        ComposedStages stages;
        try { stages = Composer.ComposeStages(request); }
        catch (ComposeException) { return null; }

        var sketch = ComposedSketch.Of(stages);
        return new LibraryBoard(request, stages, sketch, StructureSummary.Derive(stages.Unit),
            ComplaintsOf(sketch.Layout.ToJson(), sketch.Intent, request.Cell));
    }

    /// <summary>The complaints about the ground of a composed layout, read in cells of <paramref name="cell"/> blocks.</summary>
    public static IReadOnlyList<Finding> ComplaintsOf(string layoutJson, MapIntent intent, int cell) =>
    [
        .. SketchMeasures.Failed(BoardReading.Space(layoutJson, intent, cell) ?? throw new InvalidOperationException("a library board builds no ground"), SketchMeasures.Asked)
            .Where(judgement => judgement.Criterion.Verdict is not null)
            .Select(judgement => judgement.Raised()),
    ];
}
