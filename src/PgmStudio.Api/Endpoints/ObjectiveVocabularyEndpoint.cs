using FastEndpoints;
using PgmStudio.Contracts;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Endpoints;

/// <summary>Answers the monument designs, wool dyes, capture modes and defaults a map may state.</summary>
[Operation(Area.Studio, "List the goal designs, dyes and options a map may state")]
public sealed class ObjectiveVocabularyEndpoint : EndpointWithoutRequest<ObjectiveVocabularyDto>
{
    public override void Configure() { Get("/objectives/vocabulary"); }

    public override Task HandleAsync(CancellationToken ct) => Send.OkAsync(new ObjectiveVocabularyDto(
        new DestroyableVocabularyDto(
            [.. GoalLibrary.All.Select(entry => entry.Name).Where(name => !name.StartsWith("core-"))], DestroyableMaterials.All,
            ObjectiveDefaults.Recipe, ObjectiveDefaults.Materials,
            new GoalHeightDto(ObjectiveDefaults.DestroyableOver)),
        new CoreVocabularyDto(
            [.. GoalLibrary.All.Select(entry => entry.Name).Where(name => name.StartsWith("core-"))], ObjectiveDefaults.CoreRecipe,
            new GoalHeightDto(ObjectiveDefaults.CoreOver), ObjectiveDefaults.CoreLeak),
        new WoolVocabularyDto(
            [.. WoolColors.All.Select(c => new WoolColorDto(c, WoolColors.Label(c), WoolColors.Swatch[c]))],
            Auto: "auto"),
        new ControlPointVocabularyDto(
            ControlPointShapes.All, CaptureModes.All, ControlPointShapes.Square,
            ObjectiveDefaults.ControlPointSize, ObjectiveDefaults.MinControlPointSize,
            ObjectiveDefaults.MaxControlPointSize, (int)ObjectiveDefaults.ControlPointPoints,
            ObjectiveDefaults.ControlPointCaptureSeconds,
            CaptureModes.Hold)), ct);
}
