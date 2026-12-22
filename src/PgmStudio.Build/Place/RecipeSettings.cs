using PgmStudio.Build.Sketch;
using PgmStudio.Geom;

namespace PgmStudio.Build;

/// <summary>What an iron cube states.</summary>
/// <param name="Size">Its edge in blocks.</param>
/// <param name="Layer">The layer it stands on, or null for the ground.</param>
public sealed record CubeSettings(int Size, string? Layer = null);

/// <summary>What a chest states.</summary>
/// <param name="Facing">The side it opens to.</param>
/// <param name="Loadout">The loadout it holds.</param>
/// <param name="Layer">The layer it stands on, or null for the ground.</param>
public sealed record ChestSettings(Side Facing, string Loadout, string? Layer = null);

/// <summary>What a flag's banner states.</summary>
/// <param name="Color">Its colour.</param>
/// <param name="Yaw">The way it faces, or null for south.</param>
/// <param name="Layer">The layer it stands on, or null for the ground.</param>
public sealed record BannerSettings(string Color, double? Yaw = null, string? Layer = null);

/// <summary>What a goal's sky marker states.</summary>
/// <param name="Color">The damage value of its wool.</param>
public sealed record MarkerSettings(int Color);

/// <summary>What an enclosure states.</summary>
/// <param name="Copies">The drawn enclosure, then its images.</param>
public sealed record EnclosureSettings(IReadOnlyList<Enclosure> Copies);
