using PgmStudio.Intent;
using PgmStudio.Build.Recipes.Pads;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.WoolSpawns;

/// <summary>What a wool states of the room it lies in.</summary>
/// <param name="Pad">The pad it lies on.</param>
/// <param name="Chests">Where each stack of two chests stands on it.</param>
/// <param name="Lower">What the lower chest of a stack holds.</param>
/// <param name="Upper">What the upper one holds.</param>
public sealed record WoolSpawnSettings(PadSettings Pad, IReadOnlyList<Frame> Chests, IReadOnlyList<ChestItem> Lower, IReadOnlyList<ChestItem> Upper) : IOwnForm
{
    bool IOwnForm.OwnForm => Pad.Form is not null;
}
