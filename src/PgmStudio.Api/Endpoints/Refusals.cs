using FastEndpoints;
using FluentValidation.Results;
using PgmStudio.Contracts;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Endpoints;

/// <summary>Writes every refusal of the API in one envelope, as text where the request asks for
/// <c>format=text</c>.</summary>
internal static class Refusals
{
    /// <summary>The refusal body: the gate's label, the findings, and their sentences joined into one line.
    /// The findings cross as the <see cref="Finding"/> records the gate raised, whichever layer raised
    /// them.</summary>
    public static RefusalDto Of(string error, IEnumerable<Finding> findings)
    {
        var listed = findings as IReadOnlyList<Finding> ?? [.. findings];
        return new RefusalDto(error, Finding.Summarize(listed), listed);
    }

    /// <summary>Answer the refusal an operation handed back. The operation decided the status and named the
    /// gate; this is only the rendering, which is the whole division between the two layers.</summary>
    public static Task WriteAsync(HttpContext http, Refusal refusal, CancellationToken ct) =>
        WriteAsync(http, refusal.Status, refusal.Error, refusal.Findings, ct);

    /// <summary>Write the refusal directly to the response, for an endpoint whose success body is a different
    /// type — <c>Send.ResponseAsync</c> is typed to the endpoint's own response and cannot carry this.</summary>
    public static Task WriteAsync(
        HttpContext http, int status, string error, IEnumerable<Finding> findings, CancellationToken ct)
    {
        http.Response.StatusCode = status;
        var refusal = Of(error, findings);
        return TextAnswer.Wanted(http)
            ? TextAnswer.WriteAsync(http, Text(refusal), ct)
            : http.Response.WriteAsJsonAsync(refusal, ct);
    }

    /// <summary>The refusal as text: the gate's label, then one <see cref="Finding.Line"/> per finding.</summary>
    public static string Text(RefusalDto refusal) =>
        string.Concat(refusal.Findings.Select(finding => finding.Line).Prepend(refusal.Error).Select(line => line + "\n"));

    /// <summary>
    /// A document that would not parse, answered the way every other refusal is.
    ///
    /// <para>The reader says which field it stopped at and what is wrong there, so that rides in an <c>RQ1</c>
    /// finding in the one message shape (<see cref="JsonFaults"/>), its field the one it names, under
    /// <paramref name="member"/> where the document is one member of the body.</para>
    /// </summary>
    public static Task UnreadableAsync(
        HttpContext http, string error, Exception fault, CancellationToken ct, string? member = null)
        => WriteAsync(http, 400, error, [JsonFaults.Said(RequestRules.Unreadable, fault, member)], ct);

    /// <summary>
    /// The same refusal where the endpoint has a sentence rather than an exception: a body that is not the
    /// document the route takes, a required parameter absent, a value outside a closed set. All of them are
    /// <c>RQ1</c> — the request itself could not be acted on — and all of them answer <b>400</b>, because the
    /// caller is the one who can fix it.
    /// <para>The sentence is the half that makes it actionable, so it says what was expected rather than that
    /// something was wrong; <paramref name="field"/> names the parameter where one is nameable, which is what
    /// lets a client put the message beside the input rather than at the top of the page.</para>
    /// </summary>
    public static Task UnreadableAsync(
        HttpContext http, string error, string message, CancellationToken ct, string? field = null) =>
        WriteAsync(http, 400, error, [new Finding(RequestRules.Unreadable, message, Field: field)], ct);

    /// <summary>
    /// The route's subject does not exist: 404, in the envelope, naming what was looked for and the
    /// identifier it was looked for under.
    ///
    /// <para>The body is what makes the two kinds of 404 tellable apart. <c>PUT /map/typo/sketch</c> and
    /// <c>PUT /map/voidwatch/skecth</c> are the same status, and only one of them is a slug the caller can
    /// correct; an empty answer leaves them to guess which they are looking at.</para>
    /// </summary>
    public static Task NotFoundAsync(
        HttpContext http, string what, CancellationToken ct, string? named = null)
    {
        named ??= http.Request.RouteValues.TryGetValue("slug", out var slug) ? slug?.ToString()
                : http.Request.RouteValues.TryGetValue("id", out var id) ? id?.ToString()
                : null;
        return WriteAsync(http, 404, $"no such {what}",
            [new Finding(RequestRules.NoSuchSubject,
                named is { Length: > 0 }
                    ? $"{what} '{named}' does not exist"
                    : $"the path of the request names no {what}")], ct);
    }

    /// <summary>The request deletes a library entry something still uses: 409, with the entries in the way
    /// as the finding's subjects so a caller can act on them.</summary>
    public static Task InUseAsync(
        HttpContext http, string error, string message, CancellationToken ct, IReadOnlyList<string>? holding = null) =>
        WriteAsync(http, 409, error,
            [new Finding(RequestRules.InUse, message, Subjects: holding)], ct);

    /// <summary>A document the studio stored will not read back. 422, because it is data rather than a defect
    /// and writing the document again clears it.</summary>
    public static Task StoredUnreadableAsync(HttpContext http, string what, CancellationToken ct) =>
        WriteAsync(http, 422, $"stored {what} is unreadable",
            [new Finding(RequestRules.StoredUnreadable,
                $"the stored {what} of the map does not read back")], ct);

    /// <summary>Whether <paramref name="findings"/> refuse, with the refusal written; what does not refuse is added to
    /// <see cref="Complaints"/>.</summary>
    public static async Task<bool> StopAsync(
        HttpContext http, int status, string error, Findings findings, CancellationToken ct)
    {
        if (findings.Refuses)
        {
            await WriteAsync(http, status, error, findings.Refusals, ct);
            return true;
        }
        Complaints.Add(http, findings);
        return false;
    }

    /// <summary>
    /// The binder's refusals, in the envelope every other refusal already uses. A bound request DTO is
    /// refused before any handler runs — a field the JSON cannot carry into its type, a body that is not an
    /// object — and the framework's default answers <c>{statusCode, message, errors}</c>, a second shape a
    /// caller would need a second parser for.
    ///
    /// <para>Each failure becomes one <c>RQ1</c> finding naming its field, which is what
    /// <see cref="RequiredFields"/> already answers for a field that is missing rather than unreadable: the
    /// two halves of "this body will not read" say the same thing the same way. A failure the binder raises
    /// against no field in particular carries none.</para>
    /// </summary>
    public static void UseRefusalEnvelope(this ErrorOptions errors)
    {
        errors.ProducesMetadataType = typeof(RefusalDto);
        errors.ResponseBuilder = (failures, _, _) => Of(Unbound, Failed(failures));
    }

    /// <summary>The binder's refusals of a request asking for text, which the framework writes as JSON.</summary>
    public static Task UnboundAsync(HttpContext http, IEnumerable<ValidationFailure> failures, CancellationToken ct) =>
        WriteAsync(http, 400, Unbound, Failed(failures), ct);

    internal const string Unbound = "request will not read";

    private static IEnumerable<Finding> Failed(IEnumerable<ValidationFailure> failures) =>
        failures.Select(failure => new Finding(
            RequestRules.Unreadable, failure.ErrorMessage,
            Field: string.IsNullOrWhiteSpace(failure.PropertyName) ? null : Camel(failure.PropertyName)));

    /// <summary>The binder names a property as the DTO declares it; the wire carries it as the serializer
    /// writes it, and a finding's field is the caller's spelling.</summary>
    private static string Camel(string name) =>
        name.Length == 0 ? name : char.ToLowerInvariant(name[0]) + name[1..];
}
