using PgmStudio.Build.Recipes.Stated;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.Pads;

/// <summary>What a pad states.</summary>
/// <param name="Size">Its edge in blocks.</param>
/// <param name="Color">The colour of its wool, or null for a stated material.</param>
/// <param name="Form">The recipe laid for the standard pad, or null.</param>
public sealed record PadSettings(int Size, string? Color = null, StatedForm? Form = null) : IOwnForm
{
    bool IOwnForm.OwnForm => Form is not null;
}
