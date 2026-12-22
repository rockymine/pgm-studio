using FastEndpoints;
using PgmStudio.Contracts;
using PgmStudio.Build.Composition.Evaluate;

namespace PgmStudio.Api.Endpoints;

/// <summary><c>GET /api/rules/terms</c>: every evaluator term with the limit it scores a board against, anonymous and map-independent.</summary>
[Operation(Area.Rules, "List every evaluator term with the limit it scores against")]
public sealed class EvaluatorTermsEndpoint : EndpointWithoutRequest<List<TermDto>>
{
    public override void Configure() { Get("/rules/terms"); }

    private static readonly List<TermDto> Catalog =
    [
        .. LayoutEvaluator.AllTerms.Select(term => new TermDto(term.Id, term.RuleId, term is SoftTerm ? "soft" : "hard",
            term is SoftTerm { Limit: var held } ? new LimitDto(held.Name, held.Low, held.High, held.Unit) : null)),
    ];

    public override Task HandleAsync(CancellationToken ct) => Send.OkAsync(Catalog, ct);
}
