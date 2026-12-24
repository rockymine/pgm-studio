using Microsoft.JSInterop;

namespace PgmStudio.Client.Components;

/// <summary>What the pages ask of every canvas the browser scripts open.</summary>
internal static class CanvasHandle
{
    /// <summary>Puts a tool in the canvas's hand; a canvas not yet open is left alone.</summary>
    public static async Task ArmAsync(this IJSObjectReference? canvas, string tool)
    {
        if (canvas is not null) await canvas.InvokeVoidAsync("setTool", tool);
    }
}
