using PgmStudio.Build.Place;
using PgmStudio.Build.Brushes;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>What a house is built from, for a room and for a building.</summary>
/// <param name="House">The house, or null for a room on open ground.</param>
/// <param name="Foundation">The stone that levels the ground under it, in its own frame.</param>
/// <param name="Layer"><inheritdoc cref="IOnLayer.Layer" path="/summary"/></param>
public sealed record HouseSettings(StatedHouse? House, IReadOnlyList<BlockPlace>? Foundation = null, string? Layer = null) : IOnLayer
{
    /// <summary>The ground over its floor it opens.</summary>
    public IReadOnlyList<BlockPlace> Opened { get; init; } = [];
}

/// <summary>What a wool room or a spawn states.</summary>
/// <param name="Plan">The walls of the room, then those of each joined wing.</param>
/// <param name="Reach">How many courses its house reaches over its floor.</param>
/// <param name="House">The house round it, or null on open ground.</param>
/// <param name="Levels">Whether stone levels the ground under it.</param>
/// <param name="Layer"><inheritdoc cref="IOnLayer.Layer" path="/summary"/></param>
public sealed record RoomSettings(IReadOnlyList<ColumnRect> Plan, int Reach, StatedHouse? House = null, bool Levels = false, string? Layer = null) : IOnLayer;
