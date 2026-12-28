using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Components;
using PgmStudio.Vocabulary;

namespace PgmStudio.Client.Components;

/// <summary>The fields of the windows of one storey or of the gables: their form, size, sill and distance.</summary>
public partial class WindowFields
{
    /// <summary>The windows as the form states them.</summary>
    [Parameter, EditorRequired] public JsonObject Windows { get; set; } = default!;

    /// <summary>One field edited: its name and its value.</summary>
    [Parameter] public EventCallback<(string Field, JsonNode Value)> OnEdit { get; set; }

    /// <summary>What the sill height is measured from.</summary>
    [Parameter] public string SillHelp { get; set; } = "Measured up from the floor to where the window starts.";

    private const string FormField = "form", SillField = "sill", WidthField = "width", HeightField = "height", SpacingField = "spacing";

    private string Form => WindowForms.Canonical(Windows[FormField]?.GetValue<string>());

    private double? Number(string field) => Windows[field]?.GetValue<int>();

    private Task Set(string field, JsonNode value) => OnEdit.InvokeAsync((field, value));
}
