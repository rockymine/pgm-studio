using PgmStudio.Build.Dressing;
using PgmStudio.Build.Sketch;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build;

/// <summary>What an iron cube states.</summary>
/// <param name="Size">Its edge in blocks.</param>
/// <param name="Layer">The layer it stands on, or null for the ground.</param>
public sealed record CubeSettings(int Size, string? Layer = null);

/// <summary>What a chest states.</summary>
/// <param name="Items">What it holds.</param>
/// <param name="Layer">The layer it stands on, or null for the ground.</param>
public sealed record ChestSettings(IReadOnlyList<ChestItem> Items, string? Layer = null);

/// <summary>What a flag's banner states.</summary>
/// <param name="Color">Its colour.</param>
/// <param name="Yaw">The way it faces, or null for south.</param>
/// <param name="Layer">The layer it stands on, or null for the ground.</param>
public sealed record BannerSettings(string Color, double? Yaw = null, string? Layer = null);

/// <summary>What a goal's sky marker states.</summary>
/// <param name="Color">The colour of its wool.</param>
public sealed record MarkerSettings(string Color);

/// <summary>What a pad states.</summary>
/// <param name="Size">Its edge in blocks.</param>
/// <param name="Color">The colour of its wool, or null for a stated material.</param>
public sealed record PadSettings(int Size, string? Color = null);

/// <summary>What a wool states of the room it lies in.</summary>
/// <param name="Pad">The pad it lies on.</param>
/// <param name="Chests">Where each stack of two chests stands on it.</param>
/// <param name="Lower">What the lower chest of a stack holds.</param>
/// <param name="Upper">What the upper one holds.</param>
public sealed record WoolSpawnSettings(PadSettings Pad, IReadOnlyList<Frame> Chests, IReadOnlyList<ChestItem> Lower, IReadOnlyList<ChestItem> Upper);

/// <summary>What the monument of a wool states.</summary>
/// <param name="Color">The colour of the wool.</param>
public sealed record WoolMonumentSettings(string Color);

/// <summary>What an entrance line states.</summary>
/// <param name="From">One end, in its own frame.</param>
/// <param name="To">The other end.</param>
/// <param name="Layer">The layer it lies on, or null for the ground.</param>
public sealed record LineSettings(Column From, Column To, string? Layer = null);

/// <summary>An approach wall over the ground it crosses.</summary>
/// <param name="Columns">Its local columns, each with the course it starts at.</param>
/// <param name="Top">Its top course.</param>
public sealed record WallSettings(IReadOnlyList<(Column At, int Floor)> Columns, int Top);

/// <summary>The line round the build areas.</summary>
/// <param name="Columns">Its columns in its own frame.</param>
public sealed record OutlineSettings(Columns Columns);

/// <summary>A score box and what stands round it.</summary>
/// <param name="Size">The box, its width along the door.</param>
/// <param name="Color">The colour of its floor.</param>
/// <param name="Standing">The blocks that stand within its reach, in its own frame.</param>
public sealed record ScoreBoxSettings(BlockSize Size, string Color, IReadOnlySet<(int X, int Y, int Z)> Standing);

/// <summary>What an observer stand says, and to which sides.</summary>
/// <param name="Sides">The sides of its pad that carry a sign holder.</param>
/// <param name="MapName">What its signs call the map.</param>
/// <param name="Authors">Who made the map; none leaves the signs of the authors off.</param>
/// <param name="Gamemodes">What the map is played as; none leaves that line off.</param>
public sealed record ObserverSettings(IReadOnlyList<Side> Sides, string MapName, IReadOnlyList<string> Authors, IReadOnlyList<string> Gamemodes);

/// <summary>What an enclosure states.</summary>
/// <param name="Copies">The drawn enclosure, then its images.</param>
public sealed record EnclosureSettings(IReadOnlyList<Enclosure> Copies);
