using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>A line of a sign and where its recipe states it.</summary>
/// <param name="Line">The line.</param>
/// <param name="Field">Its path in the document.</param>
/// <param name="Named">The line and its recipe, in words.</param>
public sealed record StatedLine(SignLine Line, string Field, string Named);

/// <summary>The checked fields of what the blocks of a recipe hold.</summary>
public static class ContentsFields
{
    /// <summary>Every checked field.</summary>
    public static IReadOnlyList<FieldRow<StatedLine>> Rows { get; } =
    [
        new FieldRow<StatedLine, double?>("dressing", "recipes[].parts[].contents[].lines[].text", "width", DressingRules.SignLineWide,
            Severity.Complaint, new NumberIn("pixels", Most: SignFont.LineWidth),
            stated => [new FieldPlace<double?>(stated.Field, SignFont.Width(stated.Line.Text, stated.Line.Bold), stated.Named)]),
    ];

    /// <summary>The complaint for every sign line of a layout's recipes that is wider than a sign.</summary>
    public static IReadOnlyList<Finding> Complaints(string layoutJson)
    {
        try
        {
            return [.. LinesOf(DressingScope.DocOf(layoutJson)).SelectMany(line => FieldCheck.Of(Rows, line))];
        }
        catch (DressingParseException) { return []; }
    }

    private static IEnumerable<StatedLine> LinesOf(DressingDoc dressing) =>
        from recipe in dressing.Recipes
        where recipe.Value is BlocksRecipe
        from part in ((BlocksRecipe)recipe.Value).Parts.Select((part, at) => (Part: part, At: at))
        from held in (part.Part.Contents ?? []).Select((held, at) => (Held: held, At: at))
        from line in (held.Held.Lines ?? []).Select((line, at) => (Line: line, At: at))
        select new StatedLine(line.Line, $"recipes.{recipe.Key}.parts[{part.At}].contents[{held.At}].lines[{line.At}].text",
            $"the sign line '{line.Line.Text}' of recipe '{recipe.Key}'");
}
