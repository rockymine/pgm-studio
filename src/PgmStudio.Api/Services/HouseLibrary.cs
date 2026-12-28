using System.Text.Json;
using System.Text.Json.Nodes;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Contracts;
using PgmStudio.Data.Schema;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Services;

/// <summary>The library's house forms and house paints: row to request and back, their cards, and the gate a save passes.</summary>
public static class HouseLibrary
{
    /// <summary>The form a row holds.</summary>
    public static HouseStyle StyleOf(HouseStyleRow row) => HouseStyleJson.Deserialize(row.Form);

    /// <summary>The rules a row holds.</summary>
    public static IReadOnlyList<PaintRuleJson> PaintOf(HousePaintRow row) => JsonSerializer.Deserialize<List<PaintRuleJson>>(row.Rules) ?? [];

    /// <summary>The form a request states, with what is wrong with it and every field of it no form has.</summary>
    /// <param name="stated">The form as posted.</param>
    /// <param name="unread">The fields that are dropped.</param>
    public static (HouseStyle? Style, Findings Findings) Read(JsonElement stated, out IReadOnlyList<string> unread)
    {
        unread = [];
        if (stated.ValueKind != JsonValueKind.Object)
            return (null, Findings.Of(new Finding(RequestRules.Unreadable, "`style` is not the form of a house", Field: "style")));
        try
        {
            var style = HouseStyleJson.Deserialize(stated.GetRawText(), out var dropped);
            unread = [.. dropped.Select(field => $"style.{field}")];
            return (style, HouseStyleValidation.Check(style).Under("style"));
        }
        catch (JsonException fault) { return (null, Findings.Of(JsonFaults.Said(RequestRules.Unreadable, fault, "style"))); }
    }

    /// <summary>The rules a request states, with what is wrong with them and every field of them no rule has.</summary>
    /// <param name="stated">The list as posted.</param>
    /// <param name="unread">The fields that are dropped.</param>
    public static (IReadOnlyList<PaintRuleJson>? Paint, Findings Findings) ReadPaint(JsonElement stated, out IReadOnlyList<string> unread)
    {
        unread = [];
        if (stated.ValueKind != JsonValueKind.Array)
            return (null, Findings.Of(new Finding(RequestRules.Unreadable, "`paint` is not a list of paint rules", Field: "paint")));
        try
        {
            var paint = stated.Deserialize<List<PaintRuleJson>>()!;
            var checkedPaint = HousePaintFields.Check(paint);
            if (!checkedPaint.Refuses) unread = [.. DocumentShape.Unread(JsonNode.Parse(stated.GetRawText()), paint).Select(field => $"paint{field}")];
            return (paint, checkedPaint);
        }
        catch (JsonException fault) { return (null, Findings.Of(JsonFaults.Said(RequestRules.Unreadable, fault, "paint"))); }
    }

    /// <summary>The row a save of <paramref name="request"/> stores.</summary>
    /// <param name="request">The request.</param>
    /// <param name="style">The form read from it.</param>
    public static HouseStyleRow RowOf(HouseStyleSaveRequest request, HouseStyle style) => new()
    {
        Name = request.Name, Form = HouseStyleJson.Serialize(style), Footprint = HouseFootprints.Canonical(request.Footprint),
    };

    public static HousePaintRow RowOf(string name, IReadOnlyList<PaintRuleJson> paint) => new() { Name = name, Rules = JsonSerializer.Serialize(paint) };

    /// <summary>A form as its editor opens it.</summary>
    public static HouseStyleDetail ToDetail(HouseStyleRow row) =>
        new(row.Id, row.Name, JsonSerializer.Deserialize<JsonElement>(row.Form), row.Footprint, row.SeedKey is not null);

    /// <summary>A paint as its editor opens it.</summary>
    public static HousePaintDetail ToDetail(HousePaintRow row) =>
        new(row.Id, row.Name, JsonSerializer.Deserialize<JsonElement>(row.Rules), [.. PaintOf(row).Select(HousePaintFields.PaintsOf)], row.SeedKey is not null);

    /// <summary>The card of a form: the house in oak.</summary>
    public static LibraryCard CardOf(HouseStyleRow row, PictureSprites sprites) => HousePreview.CardOf(StyleOf(row), [], sprites, row.Footprint);

    /// <summary>The card of a paint, on the form of its name or a sample.</summary>
    public static LibraryCard CardOf(HousePaintRow row, IReadOnlyList<HouseStyleRow> forms, PictureSprites sprites)
    {
        var form = forms.FirstOrDefault(form => string.Equals(form.Name, row.Name, StringComparison.OrdinalIgnoreCase));
        return HousePreview.CardOf(form is null ? HousePreview.Sample : StyleOf(form), PaintOf(row), sprites, form?.Footprint);
    }
}
