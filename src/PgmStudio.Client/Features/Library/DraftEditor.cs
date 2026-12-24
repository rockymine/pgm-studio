using Microsoft.AspNetCore.Components;

namespace PgmStudio.Client.Features.Library;

/// <summary>An editor that holds a draft of a library row and draws its picture again after every edit.</summary>
public abstract class DraftEditor : ComponentBase
{
    /// <summary>Draws the picture of the draft as it stands.</summary>
    protected abstract Task Preview();

    /// <summary>Edits a draft and draws its picture; a draft that is not open stays closed.</summary>
    protected Task Edit<TDraft>(ref TDraft? draft, Func<TDraft, TDraft> edit) where TDraft : class
    {
        if (draft is null) return Task.CompletedTask;
        draft = edit(draft);
        return Preview();
    }
}
