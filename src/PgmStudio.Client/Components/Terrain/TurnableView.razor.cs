using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using PgmStudio.Contracts;

namespace PgmStudio.Client.Components;

/// <summary>The WebGL view of what an editor has open.</summary>
public partial class TurnableView : IAsyncDisposable
{
    [Parameter] public TurnablePreviewDto? Preview { get; set; }

    private ElementReference wrap;
    private IJSObjectReference? scene;
    private string? unavailable;

    private WorldColumnsDto? drawn;

    private bool mounting;

    /// <summary>Mounts the scene once the element exists and drops it with the element.</summary>
    protected override async Task OnAfterRenderAsync(bool first)
    {
        if (Preview is null)
        {
            await Drop();
            return;
        }

        if (scene is null && unavailable is null)
        {
            if (mounting) return;
            mounting = true;
            try { scene = await JS.InvokeAsync<IJSObjectReference?>("studio.mountTurnableView", wrap); }
            finally { mounting = false; }

            if (scene is null)
            {
                unavailable = "This browser can't show it in 3-D.";
                StateHasChanged();
                return;
            }
            drawn = null;
        }

        if (scene is null || ReferenceEquals(drawn, Preview.Columns)) return;
        drawn = Preview.Columns;
        await scene.InvokeVoidAsync("show");
        await scene.InvokeVoidAsync("draw", Preview.Columns);
    }

    private async Task Rotate()
    {
        if (scene is not null) await scene.InvokeVoidAsync("rotate");
    }

    private async Task Drop()
    {
        if (scene is null) return;
        var going = scene;
        scene = null;
        drawn = null;
        await going.InvokeVoidAsync("dispose");
        await going.DisposeAsync();
    }

    public async ValueTask DisposeAsync()
    {
        try { await Drop(); }
        catch (JSDisconnectedException) { }
    }
}
