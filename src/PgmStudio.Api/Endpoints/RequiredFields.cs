using System.Reflection;
using FastEndpoints;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Endpoints;

/// <summary>Refuses a request that leaves out a field its record declares non-nullable, and names every one.</summary>
internal sealed class RequiredFields : IGlobalPreProcessor
{
    public async Task PreProcessAsync(IPreProcessorContext context, CancellationToken ct)
    {
        if (context.HasValidationFailures && TextAnswer.Wanted(context.HttpContext))
        {
            await Refusals.UnboundAsync(context.HttpContext, context.ValidationFailures, ct);
            return;
        }
        if (context.Request is not { } request) return;

        var missing = request.GetType()
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.CanRead && Required(property) && Absent(property.GetValue(request)))
            .Select(SchemaFields.OnTheWire)
            .ToList();
        if (missing.Count == 0) return;

        await Refusals.WriteAsync(
            context.HttpContext, 400, "incomplete request",
            missing.Select(field => new Finding(
                RequestRules.Unreadable,
                $"the request states no `{field}`",
                Field: field)),
            ct);
    }

    /// <summary>Declared non-nullable, and of a kind a body actually carries. Value types are skipped: an
    /// <c>int</c> that was not sent is a zero and indistinguishable from one that was, so a default a caller
    /// meant cannot be told from a field they forgot, and refusing on it would refuse every legitimate
    /// request that leaned on a default.</summary>
    private static bool Required(PropertyInfo property) =>
        !property.PropertyType.IsValueType && DeclaredNullability.IsNonNullable(property);

    /// <summary>
    /// Null, and nothing else. A JSON body that omits a field binds it to null, so null <b>is</b> "not
    /// supplied" and the two need no separating.
    ///
    /// <para>Empty is a different thing and belongs to the gates. A theme binding no buckets is a theme with
    /// an empty list, not a theme missing one, and refusing it here would answer 400 where the request wants a
    /// 404. The same for a blank string: a style
    /// named <c>""</c> is a fault about the name's <i>value</i>, which is the kind of judgement the endpoint's
    /// own gate makes with a rule id that says what is wrong with it.</para>
    /// </summary>
    private static bool Absent(object? value) => value is null;
}
